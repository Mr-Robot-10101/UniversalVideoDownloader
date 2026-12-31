using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using YouTubeShortsDownloader.Models;
using YouTubeShortsDownloader.Services;

namespace YouTubeShortsDownloader
{
    public partial class MainWindow : Window
    {
        private const string MoonIconData = "M 11,8 A 5,5 0 1 1 6,3 A 4,4 0 0 0 11,8 Z";
        private const string SunIconData = "M 7,3.5 A 3.5,3.5 0 1 0 7,10.5 A 3.5,3.5 0 1 0 7,3.5 M 7,0.5 V 2 M 7,12 V 13.5 M 0.5,7 H 2 M 12,7 H 13.5 M 2.4,2.4 L 3.5,3.5 M 10.5,10.5 L 11.6,11.6 M 11.6,2.4 L 10.5,3.5 M 3.5,10.5 L 2.4,11.6";
        private const string BellOnData = "M 7,1 A 4,4 0 0 1 11,5 V 9 L 13,11 H 1 L 3,9 V 5 A 4,4 0 0 1 7,1 M 5.5,12.5 A 1.5,1.5 0 0 0 8.5,12.5";
        private const string BellOffData = "M 7,1 A 4,4 0 0 1 11,5 V 9 L 13,11 H 1 L 3,9 V 5 A 4,4 0 0 1 7,1 M 1.5,1.5 L 12.5,12.5";

        private readonly DownloaderService _downloader = new DownloaderService();
        private readonly NotificationService _notifier = new NotificationService();
        private AppSettings _settings;
        private VideoInfo? _currentInfo;
        private CancellationTokenSource? _activeCts;
        private bool _isFetching;
        private bool _isDownloading;
        private string _lastAutoClipboardUrl = "";
        private string? _lastSavedFile;
        private double _progressPercent;
        private bool _isIndeterminate;
        private bool _shimmerRunning;
        private string _statusKey = "StatusReady";
        private string _statusTone = "muted";

        public MainWindow()
        {
            InitializeComponent();
            _settings = SettingsService.Load();

            FolderTextBox.Text = !string.IsNullOrWhiteSpace(_settings.LastOutputDir) && Directory.Exists(_settings.LastOutputDir)
                ? _settings.LastOutputDir!
                : GetDefaultDownloadDir();

            ProgressTrack.SizeChanged += (s, e) =>
            {
                if (_isIndeterminate)
                    StartIndeterminateLoading(restart: true);
                else
                    UpdateProgressBarWidth(animate: false);
            };

            ApplyTheme(_settings.Theme);
            ApplyLanguage(_settings.Language);
            UpdateNotifyButtonVisual();
        }

        private string T(string key) => LocalizationService.Get(_settings.Language, key);

        private static string GetDefaultDownloadDir()
        {
            var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var downloads = Path.Combine(userProfile, "Downloads");
            return Directory.Exists(downloads)
                ? Path.Combine(downloads, "YouTube Shorts")
                : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "downloads");
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            _notifier.Initialize();
            Dispatcher.BeginInvoke(new Action(CheckClipboardAuto));
        }

        private void Window_Closing(object sender, CancelEventArgs e)
        {
            _settings.LastOutputDir = FolderTextBox.Text.Trim();
            SettingsService.Save(_settings);
            _notifier.Dispose();
        }

        private void Window_Activated(object sender, EventArgs e)
        {
            CheckClipboardAuto();
        }

        protected override void OnPreviewMouseDown(MouseButtonEventArgs e)
        {
            base.OnPreviewMouseDown(e);
            Dispatcher.BeginInvoke(new Action(CheckClipboardAuto));
        }

        private void ThemeToggleButton_Click(object sender, RoutedEventArgs e)
        {
            _settings.Theme = _settings.Theme == "light" ? "dark" : "light";
            ApplyTheme(_settings.Theme);
            SettingsService.Save(_settings);
        }

        private void LanguageToggleButton_Click(object sender, RoutedEventArgs e)
        {
            _settings.Language = _settings.Language == "si" ? "en" : "si";
            ApplyLanguage(_settings.Language);
            SettingsService.Save(_settings);
        }

        private void NotifyToggleButton_Click(object sender, RoutedEventArgs e)
        {
            _settings.NotificationsEnabled = !_settings.NotificationsEnabled;
            UpdateNotifyButtonVisual();
            SettingsService.Save(_settings);
        }

        private void UpdateNotifyButtonVisual()
        {
            bool on = _settings.NotificationsEnabled;
            NotifyToggleText.Text = on ? T("NotifyOn") : T("NotifyOff");
            NotifyIconPath.Data = Geometry.Parse(on ? BellOnData : BellOffData);
            NotifyIconPath.Stroke = on
                ? (Brush)FindResource("SuccessTextBrush")
                : (Brush)FindResource("FgMutedBrush");
            NotifyToggleText.Foreground = on
                ? (Brush)FindResource("FgBrush")
                : (Brush)FindResource("FgMutedBrush");
        }

        private void ApplyTheme(string theme)
        {
            bool isLight = string.Equals(theme, "light", StringComparison.OrdinalIgnoreCase);
            var res = Application.Current.Resources;

            if (isLight)
            {
                SetBrush(res, "BgBrush", "#F1F5F9");
                SetBrush(res, "CardBrush", "#FFFFFF");
                SetBrush(res, "ElevatedBrush", "#E2E8F0");
                SetBrush(res, "ElevatedHoverBrush", "#CBD5E1");
                SetBrush(res, "SelectedCardBrush", "#FFF1F2");
                SetBrush(res, "InputBrush", "#F8FAFC");
                SetBrush(res, "BorderBrush", "#CBD5E1");
                SetBrush(res, "BorderStrongBrush", "#94A3B8");
                SetBrush(res, "FgBrush", "#0F172A");
                SetBrush(res, "FgSecondaryBrush", "#334155");
                SetBrush(res, "FgMutedBrush", "#475569");
                SetBrush(res, "PrimarySoftBrush", "#FFE4E6");
                SetBrush(res, "PrimaryBadgeTextBrush", "#BE123C");
                SetBrush(res, "AccentSoftBrush", "#DBEAFE");
                SetBrush(res, "AccentBadgeTextBrush", "#1D4ED8");
                SetBrush(res, "SuccessSoftBrush", "#DCFCE7");
                SetBrush(res, "SuccessTextBrush", "#15803D");
                SetBrush(res, "WarningSoftBrush", "#FEF3C7");
                SetBrush(res, "PlayBtnFgBrush", "#FFFFFF");
                SetBrush(res, "ScrollThumbBrush", "#94A3B8");
                SetBrush(res, "MacTrackBrush", "#E2E8F0");

                ThemeIconPath.Data = Geometry.Parse(SunIconData);
                ThemeToggleText.Text = T("ThemeLight");
            }
            else
            {
                SetBrush(res, "BgBrush", "#0B1120");
                SetBrush(res, "CardBrush", "#131C2E");
                SetBrush(res, "ElevatedBrush", "#1D2940");
                SetBrush(res, "ElevatedHoverBrush", "#283856");
                SetBrush(res, "SelectedCardBrush", "#22172B");
                SetBrush(res, "InputBrush", "#090E1A");
                SetBrush(res, "BorderBrush", "#23314B");
                SetBrush(res, "BorderStrongBrush", "#334155");
                SetBrush(res, "FgBrush", "#F8FAFC");
                SetBrush(res, "FgSecondaryBrush", "#CBD5E1");
                SetBrush(res, "FgMutedBrush", "#94A3B8");
                SetBrush(res, "PrimarySoftBrush", "#3B1222");
                SetBrush(res, "PrimaryBadgeTextBrush", "#FDA4AF");
                SetBrush(res, "AccentSoftBrush", "#172554");
                SetBrush(res, "AccentBadgeTextBrush", "#93C5FD");
                SetBrush(res, "SuccessSoftBrush", "#052E16");
                SetBrush(res, "SuccessTextBrush", "#22C55E");
                SetBrush(res, "WarningSoftBrush", "#451A03");
                SetBrush(res, "PlayBtnFgBrush", "#052E16");
                SetBrush(res, "ScrollThumbBrush", "#2D3E5E");
                SetBrush(res, "MacTrackBrush", "#1E293B");

                ThemeIconPath.Data = Geometry.Parse(MoonIconData);
                ThemeToggleText.Text = T("ThemeDark");
            }

            UpdateNotifyButtonVisual();
            RefreshStatusVisual();
        }

        private static void SetBrush(ResourceDictionary res, string key, string hex)
        {
            var color = (Color)ColorConverter.ConvertFromString(hex);
            res[key] = new SolidColorBrush(color);
        }

        private void ApplyLanguage(string lang)
        {
            HeaderTitleText.Text = T("AppTitle");
            HeaderSubtitleText.Text = T("HeaderSubtitle");
            LanguageToggleText.Text = T("LangToggle");
            ThemeToggleText.Text = _settings.Theme == "light" ? T("ThemeLight") : T("ThemeDark");
            UpdateNotifyButtonVisual();

            UrlSectionLabel.Text = T("UrlLabel");
            UrlPlaceholder.Text = T("UrlPlaceholder");
            ClearUrlButton.Content = T("Clear");
            PasteButtonText.Text = T("Paste");
            FetchButtonText.Text = _isFetching ? T("Fetching") : T("GetResolutions");
            WebDetectButtonText.Text = T("WebDetect");

            SelectQualityLabel.Text = T("SelectQuality");
            Step1Text.Text = T("Step1");
            Step2Text.Text = T("Step2");
            Step3Text.Text = T("Step3");
            Step4Text.Text = T("Step4");

            ColQualityText.Text = T("ColQuality");
            ColTierText.Text = T("ColTier");
            ColResolutionText.Text = T("ColResolution");
            ColSizeText.Text = T("ColSize");
            ColFormatText.Text = T("ColFormat");

            EmptyTitleText.Text = T("EmptyTitle");
            EmptySubtitleText.Text = T("EmptySubtitle");

            SaveToLabel.Text = T("SaveTo");
            BrowseButton.Content = T("Browse");
            OpenFolderButton.Content = T("OpenFolder");
            PlayVideoButton.Content = T("PlayVideo");
            DownloadButtonText.Text = _isDownloading ? T("DownloadingBtn") : T("DownloadSelected");
            CancelButton.Content = T("Cancel");

            if (_currentInfo == null)
            {
                VideoTypeText.Text = T("NoVideo");
                VideoTitleText.Text = T("PreviewPlaceholderTitle");
                VideoChannelText.Text = T("PreviewPlaceholderChannel");
                FormatCountText.Text = T("FormatHintIdle");
            }
            else
            {
                VideoTypeText.Text = string.IsNullOrWhiteSpace(_currentInfo.Platform)
                    ? (_currentInfo.IsShort ? T("BadgeShort") : T("BadgeVideo"))
                    : _currentInfo.Platform;
                VideoChannelText.Text = T("ChannelPrefix") + _currentInfo.Uploader;
            }

            UpdateUrlValidationVisual();
            RefreshStatusVisual();
        }

        private void CheckClipboardAuto()
        {
            if (_isFetching || _isDownloading)
                return;

            string clip;
            try
            {
                if (!Clipboard.ContainsText())
                    return;
                clip = (Clipboard.GetText() ?? "").Trim();
            }
            catch
            {
                return;
            }

            if (string.IsNullOrEmpty(clip) || clip.Length > 500)
                return;

            if (clip == _lastAutoClipboardUrl || clip == UrlTextBox.Text.Trim())
                return;

            if (!UrlHelper.IsAutoClipboardVideoUrl(clip))
                return;

            string normalized;
            try
            {
                normalized = UrlHelper.NormalizeVideoUrl(clip);
            }
            catch (InvalidUrlException)
            {
                return;
            }

            _lastAutoClipboardUrl = clip;
            UrlTextBox.Text = normalized;
            _ = FetchAsync();
        }

        private void UrlTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            UpdateUrlValidationVisual();
        }

        private void UpdateUrlValidationVisual()
        {
            var val = UrlTextBox.Text.Trim();
            bool hasText = !string.IsNullOrEmpty(val);
            UrlPlaceholder.Visibility = hasText ? Visibility.Collapsed : Visibility.Visible;
            ClearUrlButton.Visibility = hasText ? Visibility.Visible : Visibility.Collapsed;

            if (!hasText)
            {
                UrlHintText.Text = T("UrlHintDefault");
                UrlHintText.Foreground = (Brush)FindResource("FgMutedBrush");
                UrlWell.BorderBrush = (Brush)FindResource("BorderBrush");
                return;
            }

            try
            {
                UrlHelper.NormalizeVideoUrl(val);
                UrlHintText.Text = T("UrlHintValid");
                UrlHintText.Foreground = (Brush)FindResource("SuccessTextBrush");
                UrlWell.BorderBrush = (Brush)FindResource("SuccessBrush");
            }
            catch (InvalidUrlException)
            {
                UrlHintText.Text = T("UrlHintInvalid");
                UrlHintText.Foreground = (Brush)FindResource("WarningBrush");
                UrlWell.BorderBrush = (Brush)FindResource("WarningBrush");
            }
        }

        private void UrlTextBox_GotFocus(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(UrlTextBox.Text))
                UrlWell.BorderBrush = (Brush)FindResource("AccentBrush");
        }

        private void UrlTextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(UrlTextBox.Text))
                UrlWell.BorderBrush = (Brush)FindResource("BorderBrush");
        }

        private void UrlTextBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                _ = FetchAsync();
                e.Handled = true;
            }
        }

        private void ClearUrlButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (Clipboard.ContainsText())
                {
                    var clip = (Clipboard.GetText() ?? "").Trim();
                    if (!string.IsNullOrEmpty(clip))
                        _lastAutoClipboardUrl = clip;
                }
            }
            catch
            {
            }

            UrlTextBox.Text = "";
            UrlTextBox.Focus();
        }

        private void PasteButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (!Clipboard.ContainsText())
                {
                    SetStatusKey("StatusClipboardEmpty", "warning");
                    return;
                }

                var clip = (Clipboard.GetText() ?? "").Trim();
                if (!string.IsNullOrEmpty(clip))
                {
                    _lastAutoClipboardUrl = clip;
                    UrlTextBox.Text = clip;
                    if (clip.Contains(".") && !_isFetching && !_isDownloading)
                        _ = FetchAsync();
                }
            }
            catch
            {
                SetStatusKey("StatusClipboardErr", "warning");
            }
        }

        private void FetchButton_Click(object sender, RoutedEventArgs e)
        {
            _ = FetchAsync();
        }

        private void WebDetectButton_Click(object sender, RoutedEventArgs e)
        {
            _ = OpenWebDetectorAsync();
        }

        private async Task OpenWebDetectorAsync()
        {
            if (_isFetching || _isDownloading)
                return;

            var rawUrl = UrlTextBox.Text.Trim();
            if (string.IsNullOrEmpty(rawUrl))
            {
                SetStatusKey("StatusMissingUrl", "warning");
                UrlTextBox.Focus();
                return;
            }

            string normalized;
            try
            {
                normalized = UrlHelper.NormalizeVideoUrl(rawUrl);
            }
            catch (InvalidUrlException ex)
            {
                SetStatusLiteral(ex.Message, "error");
                return;
            }

            SetStatusKey("StatusOpeningSniffer", "accent");
            var sniffer = new BrowserSnifferWindow(normalized, _settings.Language)
            {
                Owner = this
            };

            if (sniffer.ShowDialog() == true && sniffer.SelectedStream != null)
            {
                await FetchCapturedStreamAsync(sniffer.SelectedStream, normalized);
            }
            else if (_currentInfo == null)
            {
                SetStep(0, 0);
                SetStatusKey("StatusSniffCancelled", "warning");
            }
        }

        private async Task FetchCapturedStreamAsync(CapturedStreamItem stream, string pageUrl)
        {
            _isFetching = true;
            _lastSavedFile = null;
            PlayVideoButton.Visibility = Visibility.Collapsed;
            FetchButton.IsEnabled = false;
            WebDetectButton.IsEnabled = false;
            FetchButtonText.Text = T("Fetching");
            DownloadButton.IsEnabled = false;
            SetProgress(0, "AccentBrush");
            StartIndeterminateLoading();
            SetStep(1, 0);
            SetStatusKey("StatusFetching", "accent");

            _activeCts?.Dispose();
            _activeCts = new CancellationTokenSource();
            var ct = _activeCts.Token;

            try
            {
                var headers = new System.Collections.Generic.Dictionary<string, string>();
                if (!string.IsNullOrWhiteSpace(stream.Referer))
                    headers["Referer"] = stream.Referer;
                if (!string.IsNullOrWhiteSpace(stream.Origin))
                    headers["Origin"] = stream.Origin;
                if (!string.IsNullOrWhiteSpace(stream.CookieHeader))
                    headers["Cookie"] = stream.CookieHeader;

                string platformLabel = "WEB VIDEO";
                try
                {
                    platformLabel = new Uri(pageUrl).Host.Replace("www.", "").ToUpperInvariant();
                }
                catch { }

                var info = await _downloader.FetchVideoInfoAsync(
                    stream.StreamUrl,
                    ct,
                    userAgent: stream.UserAgent,
                    customHeaders: headers,
                    overrideTitle: stream.PageTitle,
                    overridePlatform: platformLabel);

                _currentInfo = info;
                ApplyVideoPreview(info);
                _ = LoadThumbnailAsync(info.ThumbnailUrl, ct);

                ResolutionListBox.ItemsSource = info.Options;
                EmptyStatePanel.Visibility = Visibility.Collapsed;
                ResolutionListBox.Visibility = Visibility.Visible;

                var preferred = info.Options.FirstOrDefault(o => !o.IsAudioOnly && o.ResolutionTier == 1080)
                    ?? info.Options.FirstOrDefault();
                if (preferred != null)
                {
                    ResolutionListBox.SelectedItem = preferred;
                    ResolutionListBox.ScrollIntoView(preferred);
                }

                FormatCountText.Text = $"{info.Options.Count} • {T("FormatHintIdle")}";
                DownloadButton.IsEnabled = true;
                SetStep(2, 1);
                SetStatusKey("StatusSelectPrompt", "success");
            }
            catch (OperationCanceledException)
            {
                SetStep(0, 0);
                SetStatusKey("StatusFetchCancelled", "warning");
            }
            catch (Exception ex)
            {
                SetStep(0, 0);
                SetStatusKey("StatusFetchFailed", "error");
                MessageBox.Show(this, ex.Message, "Fetch Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                _isFetching = false;
                StopIndeterminateLoading();
                FetchButton.IsEnabled = true;
                WebDetectButton.IsEnabled = true;
                FetchButtonText.Text = T("GetResolutions");
                if (_currentInfo != null)
                    DownloadButton.IsEnabled = true;
            }
        }

        private async Task FetchAsync()
        {
            if (_isFetching || _isDownloading)
                return;

            var url = UrlTextBox.Text.Trim();
            if (string.IsNullOrEmpty(url))
            {
                SetStatusKey("StatusMissingUrl", "warning");
                UrlTextBox.Focus();
                return;
            }

            _isFetching = true;
            _lastSavedFile = null;
            PlayVideoButton.Visibility = Visibility.Collapsed;
            FetchButton.IsEnabled = false;
            WebDetectButton.IsEnabled = false;
            FetchButtonText.Text = T("Fetching");
            DownloadButton.IsEnabled = false;
            SetProgress(0, "AccentBrush");
            StartIndeterminateLoading();
            SetStep(1, 0);
            SetStatusKey("StatusFetching", "accent");

            _activeCts?.Dispose();
            _activeCts = new CancellationTokenSource();
            var ct = _activeCts.Token;

            bool openSnifferAfter = false;
            string normalizedForSniffer = url;

            try
            {
                normalizedForSniffer = UrlHelper.NormalizeVideoUrl(url);
                var info = await _downloader.FetchVideoInfoAsync(normalizedForSniffer, ct);
                _currentInfo = info;

                ApplyVideoPreview(info);
                _ = LoadThumbnailAsync(info.ThumbnailUrl, ct);

                ResolutionListBox.ItemsSource = info.Options;
                EmptyStatePanel.Visibility = Visibility.Collapsed;
                ResolutionListBox.Visibility = Visibility.Visible;

                var preferred = info.Options.FirstOrDefault(o => !o.IsAudioOnly && o.ResolutionTier == 1080)
                    ?? info.Options.FirstOrDefault();
                if (preferred != null)
                {
                    ResolutionListBox.SelectedItem = preferred;
                    ResolutionListBox.ScrollIntoView(preferred);
                }

                FormatCountText.Text = $"{info.Options.Count} • {T("FormatHintIdle")}";
                DownloadButton.IsEnabled = true;
                SetStep(2, 1);
                SetStatusKey("StatusSelectPrompt", "success");
            }
            catch (OperationCanceledException)
            {
                SetStep(0, 0);
                SetStatusKey("StatusFetchCancelled", "warning");
            }
            catch (InvalidUrlException ex)
            {
                SetStep(0, 0);
                SetStatusLiteral(ex.Message, "error");
            }
            catch (Exception ex)
            {
                if (DownloaderService.IsUnsupportedOrNoVideoError(ex.Message))
                {
                    openSnifferAfter = true;
                }
                else
                {
                    SetStep(0, 0);
                    SetStatusKey("StatusFetchFailed", "error");
                    MessageBox.Show(this, ex.Message, "Fetch Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            finally
            {
                _isFetching = false;
                StopIndeterminateLoading();
                FetchButton.IsEnabled = true;
                WebDetectButton.IsEnabled = true;
                FetchButtonText.Text = T("GetResolutions");
                if (_currentInfo != null)
                    DownloadButton.IsEnabled = true;
            }

            if (openSnifferAfter)
            {
                await OpenWebDetectorAsync();
            }
        }

        private void ApplyVideoPreview(VideoInfo info)
        {
            if (info.IsShort)
            {
                VideoTypeBadge.Background = (Brush)FindResource("PrimaryBrush");
                VideoTypeText.Foreground = Brushes.White;
            }
            else
            {
                VideoTypeBadge.Background = (Brush)FindResource("AccentBrush");
                VideoTypeText.Foreground = Brushes.White;
            }
            VideoTypeText.Text = string.IsNullOrWhiteSpace(info.Platform)
                ? (info.IsShort ? T("BadgeShort") : T("BadgeVideo"))
                : info.Platform;

            ThumbDurationText.Text = UrlHelper.FormatDuration(info.Duration);
            ThumbDurationPill.Visibility = info.Duration > 0 ? Visibility.Visible : Visibility.Collapsed;
            MetaViewsText.Text = UrlHelper.FormatViews(info.ViewCount);
            VideoTitleText.Text = info.Title;
            VideoChannelText.Text = T("ChannelPrefix") + info.Uploader;
        }

        private async Task LoadThumbnailAsync(string thumbUrl, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(thumbUrl))
            {
                ThumbnailImage.Visibility = Visibility.Collapsed;
                ThumbPlaceholder.Visibility = Visibility.Visible;
                return;
            }

            try
            {
                using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) })
                {
                    var bytes = await http.GetByteArrayAsync(thumbUrl);
                    ct.ThrowIfCancellationRequested();

                    var bmp = new BitmapImage();
                    using (var ms = new MemoryStream(bytes))
                    {
                        bmp.BeginInit();
                        bmp.CacheOption = BitmapCacheOption.OnLoad;
                        bmp.StreamSource = ms;
                        bmp.EndInit();
                        bmp.Freeze();
                    }

                    ThumbnailImage.Source = bmp;
                    ThumbnailImage.Visibility = Visibility.Visible;
                    ThumbPlaceholder.Visibility = Visibility.Collapsed;
                }
            }
            catch
            {
                ThumbnailImage.Visibility = Visibility.Collapsed;
                ThumbPlaceholder.Visibility = Visibility.Visible;
            }
        }

        private void DownloadButton_Click(object sender, RoutedEventArgs e)
        {
            _ = DownloadAsync();
        }

        private async Task DownloadAsync()
        {
            if (_currentInfo == null || _isFetching || _isDownloading)
                return;

            var option = ResolutionListBox.SelectedItem as ResolutionOption;
            if (option == null)
            {
                SetStatusKey("StatusNoSelection", "warning");
                return;
            }

            var outDir = string.IsNullOrWhiteSpace(FolderTextBox.Text)
                ? GetDefaultDownloadDir()
                : FolderTextBox.Text.Trim();

            _settings.LastOutputDir = outDir;
            SettingsService.Save(_settings);

            _isDownloading = true;
            _lastSavedFile = null;
            PlayVideoButton.Visibility = Visibility.Collapsed;
            FetchButton.IsEnabled = false;
            WebDetectButton.IsEnabled = false;
            DownloadButton.IsEnabled = false;
            DownloadButtonText.Text = T("DownloadingBtn");
            CancelButton.IsEnabled = true;
            SetProgress(0, "PrimaryBrush");
            SetStep(2, 1);
            SetStatusKey("StatusStarting", "muted");

            _activeCts?.Dispose();
            _activeCts = new CancellationTokenSource();
            var ct = _activeCts.Token;

            var progress = new Progress<DownloadProgressInfo>(p =>
            {
                if (p.Phase == "ffmpeg")
                {
                    SetProgress(p.Percent, "AccentBrush");
                    SetStep(2, 1);
                    SetStatusLiteral(p.Message, "accent");
                }
                else if (p.Phase == "preparing")
                {
                    SetProgress(p.Percent, "AccentBrush");
                    SetStep(2, 1);
                    SetStatusLiteral(p.Message, "muted");
                }
                else if (p.Phase == "processing")
                {
                    SetProgress(99, "AccentBrush");
                    SetStep(3, 2);
                    SetStatusKey("StatusMerging", "accent");
                }
                else
                {
                    SetProgress(p.Percent, "PrimaryBrush");
                    SetStep(2, 1);
                    SetStatusLiteral(p.Message, "muted");
                }
            });

            try
            {
                var savedPath = await _downloader.DownloadVideoAsync(_currentInfo, option, outDir, progress, ct);
                _lastSavedFile = savedPath;
                SetProgress(100, "SuccessBrush");
                SetStep(4, 4);
                SetStatusLiteral(T("StatusSavedPrefix") + Path.GetFileName(savedPath), "success");
                PlayVideoButton.Visibility = Visibility.Visible;

                if (_settings.NotificationsEnabled)
                {
                    _notifier.NotifyDownloadComplete(
                        savedPath,
                        T("NotifyCompleteTitle"),
                        T("NotifyCompleteBody"));
                }
            }
            catch (OperationCanceledException)
            {
                SetProgress(0, "PrimaryBrush");
                SetStep(2, 1);
                SetStatusKey("StatusDownloadCancelled", "warning");
            }
            catch (Exception ex)
            {
                SetStep(2, 1);
                SetStatusKey("StatusDownloadFailed", "error");
                MessageBox.Show(this, ex.Message, "Download Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                _isDownloading = false;
                FetchButton.IsEnabled = true;
                WebDetectButton.IsEnabled = true;
                DownloadButton.IsEnabled = true;
                DownloadButtonText.Text = T("DownloadSelected");
                CancelButton.IsEnabled = false;
            }
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            if (_isDownloading || _isFetching)
            {
                CancelButton.IsEnabled = false;
                SetStatusKey("StatusCancelling", "warning");
                _activeCts?.Cancel();
            }
        }

        private void BrowseButton_Click(object sender, RoutedEventArgs e)
        {
            var initial = Directory.Exists(FolderTextBox.Text.Trim())
                ? FolderTextBox.Text.Trim()
                : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

            var dlg = new OpenFileDialog
            {
                Title = "Select Download Folder",
                CheckFileExists = false,
                CheckPathExists = true,
                ValidateNames = false,
                FileName = "Select Folder",
                InitialDirectory = initial
            };

            if (dlg.ShowDialog(this) == true)
            {
                var dir = Path.GetDirectoryName(dlg.FileName);
                if (!string.IsNullOrEmpty(dir))
                {
                    FolderTextBox.Text = dir;
                    _settings.LastOutputDir = dir;
                    SettingsService.Save(_settings);
                }
            }
        }

        private void OpenFolderButton_Click(object sender, RoutedEventArgs e)
        {
            var dir = string.IsNullOrWhiteSpace(FolderTextBox.Text)
                ? GetDefaultDownloadDir()
                : FolderTextBox.Text.Trim();
            Directory.CreateDirectory(dir);
            Process.Start(new ProcessStartInfo { FileName = dir, UseShellExecute = true });
        }

        private void PlayVideoButton_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrEmpty(_lastSavedFile) && File.Exists(_lastSavedFile))
            {
                Process.Start(new ProcessStartInfo { FileName = _lastSavedFile, UseShellExecute = true });
            }
        }

        private void ResolutionListBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && DownloadButton.IsEnabled)
            {
                _ = DownloadAsync();
                e.Handled = true;
            }
        }

        private void StartIndeterminateLoading(bool restart = false)
        {
            if (_isIndeterminate && !restart)
                return;

            _isIndeterminate = true;
            StopShimmer();
            ProgressFill.BeginAnimation(WidthProperty, null);
            ProgressFill.Width = 0;
            PercentText.Text = "...";
            IndeterminateBar.Visibility = Visibility.Visible;

            double trackWidth = ProgressTrack.ActualWidth > 0 ? ProgressTrack.ActualWidth : 460;
            var anim = new DoubleAnimation
            {
                From = -150,
                To = trackWidth + 20,
                Duration = TimeSpan.FromMilliseconds(1150),
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
                RepeatBehavior = RepeatBehavior.Forever
            };
            IndeterminateTransform.BeginAnimation(TranslateTransform.XProperty, anim);
        }

        private void StopIndeterminateLoading()
        {
            if (!_isIndeterminate)
                return;

            _isIndeterminate = false;
            IndeterminateTransform.BeginAnimation(TranslateTransform.XProperty, null);
            IndeterminateBar.Visibility = Visibility.Collapsed;
            PercentText.Text = $"{_progressPercent:0}%";
        }

        private void StartShimmer()
        {
            if (_shimmerRunning)
                return;
            _shimmerRunning = true;
            ProgressShimmer.Opacity = 1.0;

            double maxTravel = Math.Max(220, ProgressTrack.ActualWidth);
            var anim = new DoubleAnimation
            {
                From = -72,
                To = maxTravel,
                Duration = TimeSpan.FromMilliseconds(1250),
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
                RepeatBehavior = RepeatBehavior.Forever
            };
            ShimmerTransform.BeginAnimation(TranslateTransform.XProperty, anim);
        }

        private void StopShimmer()
        {
            if (!_shimmerRunning)
                return;
            _shimmerRunning = false;
            ShimmerTransform.BeginAnimation(TranslateTransform.XProperty, null);
            ProgressShimmer.Opacity = 0.0;
        }

        private static LinearGradientBrush BuildMacGradient(string brushKey)
        {
            Color c1, c2;
            switch (brushKey)
            {
                case "SuccessBrush":
                    c1 = (Color)ColorConverter.ConvertFromString("#30D158");
                    c2 = (Color)ColorConverter.ConvertFromString("#34C759");
                    break;
                case "AccentBrush":
                    c1 = (Color)ColorConverter.ConvertFromString("#0A84FF");
                    c2 = (Color)ColorConverter.ConvertFromString("#5AC8FA");
                    break;
                default:
                    c1 = (Color)ColorConverter.ConvertFromString("#FF2D55");
                    c2 = (Color)ColorConverter.ConvertFromString("#FF6482");
                    break;
            }
            return new LinearGradientBrush(c1, c2, new Point(0, 0), new Point(1, 0));
        }

        private void SetProgress(double percent, string brushKey)
        {
            StopIndeterminateLoading();
            _progressPercent = Math.Max(0, Math.Min(100, percent));
            PercentText.Text = $"{_progressPercent:0}%";
            ProgressFill.Background = BuildMacGradient(brushKey);

            if (_progressPercent > 0 && _progressPercent < 100)
                StartShimmer();
            else
                StopShimmer();

            UpdateProgressBarWidth(animate: _progressPercent > 0);
        }

        private void UpdateProgressBarWidth(bool animate = true)
        {
            double trackWidth = ProgressTrack.ActualWidth;
            if (trackWidth <= 0)
                return;

            double targetWidth = trackWidth * (_progressPercent / 100.0);
            if (!animate || targetWidth <= 0)
            {
                ProgressFill.BeginAnimation(WidthProperty, null);
                ProgressFill.Width = targetWidth;
                return;
            }

            var anim = new DoubleAnimation
            {
                To = targetWidth,
                Duration = TimeSpan.FromMilliseconds(220),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
                FillBehavior = FillBehavior.HoldEnd
            };
            ProgressFill.BeginAnimation(WidthProperty, anim);
        }

        private void SetStep(int activeStep, int completedUpTo)
        {
            var pills = new[]
            {
                (1, Step1Pill, Step1Text),
                (2, Step2Pill, Step2Text),
                (3, Step3Pill, Step3Text),
                (4, Step4Pill, Step4Text),
            };

            foreach (var (idx, border, label) in pills)
            {
                if (idx <= completedUpTo)
                {
                    border.Background = (Brush)FindResource("SuccessSoftBrush");
                    border.BorderBrush = (Brush)FindResource("SuccessBrush");
                    label.Foreground = (Brush)FindResource("SuccessTextBrush");
                }
                else if (idx == activeStep)
                {
                    border.Background = (Brush)FindResource("AccentBrush");
                    border.BorderBrush = (Brush)FindResource("AccentBrush");
                    label.Foreground = Brushes.White;
                }
                else
                {
                    border.Background = (Brush)FindResource("InputBrush");
                    border.BorderBrush = (Brush)FindResource("BorderBrush");
                    label.Foreground = (Brush)FindResource("FgMutedBrush");
                }
            }
        }

        private void SetStatusKey(string key, string tone)
        {
            _statusKey = key;
            _statusTone = tone;
            StatusText.Text = T(key);
            ApplyStatusBrush(tone);
        }

        private void SetStatusLiteral(string text, string tone)
        {
            _statusKey = "";
            _statusTone = tone;
            StatusText.Text = text;
            ApplyStatusBrush(tone);
        }

        private void RefreshStatusVisual()
        {
            if (!string.IsNullOrEmpty(_statusKey))
                StatusText.Text = T(_statusKey);
            ApplyStatusBrush(_statusTone);
        }

        private void ApplyStatusBrush(string tone)
        {
            Brush brush;
            switch (tone)
            {
                case "success":
                    brush = (Brush)FindResource("SuccessTextBrush");
                    break;
                case "warning":
                    brush = (Brush)FindResource("WarningBrush");
                    break;
                case "error":
                    brush = (Brush)FindResource("PrimaryBrush");
                    break;
                case "accent":
                    brush = (Brush)FindResource("AccentBadgeTextBrush");
                    break;
                default:
                    brush = (Brush)FindResource("FgSecondaryBrush");
                    break;
            }

            StatusDot.Fill = brush;
            StatusText.Foreground = tone == "muted" ? (Brush)FindResource("FgSecondaryBrush") : brush;
        }
    }
}
