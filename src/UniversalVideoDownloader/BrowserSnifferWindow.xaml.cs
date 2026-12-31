using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using YouTubeShortsDownloader.Models;
using YouTubeShortsDownloader.Services;

namespace YouTubeShortsDownloader
{
    public partial class BrowserSnifferWindow : Window
    {
        private readonly string _targetUrl;
        private readonly string _language;
        private readonly ObservableCollection<CapturedStreamItem> _streams = new ObservableCollection<CapturedStreamItem>();
        private readonly HashSet<string> _seenUrls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly DispatcherTimer _domPollTimer;
        private bool _isClosing;

        public CapturedStreamItem? SelectedStream { get; private set; }

        public BrowserSnifferWindow(string targetUrl, string language)
        {
            InitializeComponent();
            _targetUrl = targetUrl;
            _language = language;
            StreamsListBox.ItemsSource = _streams;

            if (_language == "si")
            {
                Title = "Web Video Detector (ඕනෑම වෙබ් අඩවියක්)";
                SnifferTitleText.Text = "Built-in Web Video Detector";
                SnifferHintText.Text = "Page එක load වෙනකම් ඉන්න හෝ video එකේ Play ▶ click කරන්න. හමුවන videos පහතින් පෙන්වයි.";
                DetectedStreamsLabel.Text = "හඳුනාගත් වීඩියෝ (DETECTED STREAMS)";
                DetectedHelpText.Text = "අවශ්‍ය stream එකේ 'Get Resolutions' click කරන්න";
                NoStreamsYetText.Text = "වීඩියෝ සොයමින්... Video එක auto-play නොවුණොත් ඉහත player එකේ Play ▶ click කරන්න.";
            }

            _domPollTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.8) };
            _domPollTimer.Tick += async (s, e) => await ScanDomForVideosAsync();
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                var userDataDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "YouTubeShortsDownloader",
                    "WebView2");
                Directory.CreateDirectory(userDataDir);

                var env = await CoreWebView2Environment.CreateAsync(null, userDataDir);
                await WebView.EnsureCoreWebView2Async(env);

                if (_isClosing)
                    return;

                var core = WebView.CoreWebView2;
                core.Settings.AreDevToolsEnabled = false;
                core.Settings.IsStatusBarEnabled = false;

                core.WebResourceResponseReceived += Core_WebResourceResponseReceived;
                core.NavigationCompleted += async (s, args) => await ScanDomForVideosAsync();

                WebView.Source = new Uri(_targetUrl);
                _domPollTimer.Start();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    this,
                    $"Could not initialize Edge WebView2 video detector:\n{ex.Message}",
                    "Browser Detector Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                Close();
            }
        }

        private void Window_Closing(object sender, CancelEventArgs e)
        {
            _isClosing = true;
            _domPollTimer.Stop();
            try
            {
                if (WebView.CoreWebView2 != null)
                {
                    WebView.CoreWebView2.WebResourceResponseReceived -= Core_WebResourceResponseReceived;
                    WebView.CoreWebView2.Stop();
                }
                WebView.Dispose();
            }
            catch
            {
            }
        }

        private async void Core_WebResourceResponseReceived(object? sender, CoreWebView2WebResourceResponseReceivedEventArgs e)
        {
            if (_isClosing)
                return;

            try
            {
                var url = e.Request.Uri;
                if (string.IsNullOrWhiteSpace(url) || !url.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                    return;

                if (e.Response.StatusCode < 200 || e.Response.StatusCode >= 400)
                    return;

                string contentType = "";
                try
                {
                    if (e.Response.Headers.Contains("Content-Type"))
                        contentType = e.Response.Headers.GetHeader("Content-Type") ?? "";
                }
                catch { }

                long contentLength = 0;
                try
                {
                    if (e.Response.Headers.Contains("Content-Length"))
                        long.TryParse(e.Response.Headers.GetHeader("Content-Length"), out contentLength);
                }
                catch { }

                var kind = ClassifyStream(url, contentType, contentLength);
                if (kind == null)
                    return;

                string referer = "";
                try
                {
                    if (e.Request.Headers.Contains("Referer"))
                        referer = e.Request.Headers.GetHeader("Referer") ?? "";
                }
                catch { }

                if (string.IsNullOrWhiteSpace(referer))
                    referer = WebView.Source?.AbsoluteUri ?? _targetUrl;

                string origin = "";
                try
                {
                    if (e.Request.Headers.Contains("Origin"))
                        origin = e.Request.Headers.GetHeader("Origin") ?? "";
                }
                catch { }

                await AddDetectedStreamAsync(url, kind, referer, origin, contentLength);
            }
            catch
            {
            }
        }

        private async Task ScanDomForVideosAsync()
        {
            if (_isClosing || WebView.CoreWebView2 == null)
                return;

            try
            {
                const string js = @"
                    (function() {
                        var urls = [];
                        document.querySelectorAll('video, video source').forEach(function(el) {
                            var s = el.currentSrc || el.src;
                            if (s && s.startsWith('http')) urls.push(s);
                        });
                        return JSON.stringify(urls);
                    })();";
                var resultJson = await WebView.CoreWebView2.ExecuteScriptAsync(js);
                var innerJson = JsonSerializer.Deserialize<string>(resultJson);
                if (string.IsNullOrWhiteSpace(innerJson))
                    return;

                var urls = JsonSerializer.Deserialize<List<string>>(innerJson!);
                if (urls == null)
                    return;

                var pageUrl = WebView.Source?.AbsoluteUri ?? _targetUrl;
                foreach (var u in urls)
                {
                    var kind = ClassifyStream(u, "", 0);
                    if (kind != null)
                        await AddDetectedStreamAsync(u, kind, pageUrl, "", 0);
                }
            }
            catch
            {
            }
        }

        private async Task AddDetectedStreamAsync(string streamUrl, string kind, string referer, string origin, long sizeBytes)
        {
            if (_isClosing)
                return;

            lock (_seenUrls)
            {
                if (_seenUrls.Contains(streamUrl))
                    return;
                _seenUrls.Add(streamUrl);
            }

            string userAgent = "";
            string cookieHeader = "";
            string pageTitle = "";

            try
            {
                if (WebView.CoreWebView2 != null)
                {
                    userAgent = WebView.CoreWebView2.Settings.UserAgent ?? "";
                    pageTitle = WebView.CoreWebView2.DocumentTitle ?? "";

                    var cookies = await WebView.CoreWebView2.CookieManager.GetCookiesAsync(streamUrl);
                    if (cookies != null && cookies.Count > 0)
                    {
                        cookieHeader = string.Join("; ", cookies.Select(c => $"{c.Name}={c.Value}"));
                    }
                }
            }
            catch
            {
            }

            string host = "";
            try { host = new Uri(streamUrl).Host; } catch { host = "stream"; }

            var item = new CapturedStreamItem
            {
                StreamUrl = streamUrl,
                Referer = referer,
                Origin = origin,
                UserAgent = userAgent,
                CookieHeader = cookieHeader,
                PageTitle = pageTitle,
                KindLabel = kind,
                SizeBytes = sizeBytes,
                SizeText = sizeBytes > 0 ? UrlHelper.FormatBytes(sizeBytes) : (kind == "HLS" ? "Adaptive" : ""),
                HostLabel = host,
                ShortUrl = streamUrl.Length > 72 ? streamUrl.Substring(0, 69) + "..." : streamUrl
            };

            if (_isClosing)
                return;

            Dispatcher.Invoke(() =>
            {
                // Prefer HLS master playlists & MP4 at top of list
                if (kind == "HLS")
                    _streams.Insert(0, item);
                else
                    _streams.Add(item);

                NoStreamsYetText.Visibility = Visibility.Collapsed;
                StreamsListBox.Visibility = Visibility.Visible;
                StreamCountBadge.Text = _language == "si"
                    ? $"වීඩියෝ {_streams.Count} හමුවුණා"
                    : (_streams.Count == 1 ? "1 stream found" : $"{_streams.Count} streams found");
            });
        }

        public static string? ClassifyStream(string url, string contentType, long contentLength) =>
            UrlHelper.ClassifyMediaStream(url, contentType, contentLength);

        private void UseStreamButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is CapturedStreamItem item)
            {
                SelectedStream = item;
                DialogResult = true;
                Close();
            }
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
