using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Media;
using System.Windows.Forms;
using Application = System.Windows.Application;
using ToolTipIcon = System.Windows.Forms.ToolTipIcon;

namespace YouTubeShortsDownloader.Services
{
    public sealed class NotificationService : IDisposable
    {
        private NotifyIcon? _trayIcon;
        private string? _lastFilePath;

        public void Initialize()
        {
            if (_trayIcon != null)
                return;

            try
            {
                Icon? icon = null;
                var uri = new Uri("pack://application:,,,/Assets/app_icon.ico", UriKind.Absolute);
                var streamInfo = Application.GetResourceStream(uri);
                if (streamInfo != null)
                {
                    using var stream = streamInfo.Stream;
                    icon = new Icon(stream);
                }

                _trayIcon = new NotifyIcon
                {
                    Icon = icon ?? SystemIcons.Application,
                    Visible = true,
                    Text = "YouTube Shorts Downloader"
                };

                _trayIcon.BalloonTipClicked += (s, e) =>
                {
                    if (!string.IsNullOrEmpty(_lastFilePath) && File.Exists(_lastFilePath))
                    {
                        try
                        {
                            Process.Start(new ProcessStartInfo { FileName = _lastFilePath, UseShellExecute = true });
                        }
                        catch
                        {
                        }
                    }
                };
            }
            catch
            {
                _trayIcon = null;
            }
        }

        public void NotifyDownloadComplete(string filePath, string title, string bodyFormat)
        {
            _lastFilePath = filePath;

            try
            {
                SystemSounds.Asterisk.Play();
            }
            catch
            {
            }

            try
            {
                if (_trayIcon == null)
                    Initialize();

                if (_trayIcon != null)
                {
                    var fileName = Path.GetFileName(filePath);
                    var body = string.Format(bodyFormat, fileName);
                    _trayIcon.ShowBalloonTip(4500, title, body, ToolTipIcon.Info);
                }
            }
            catch
            {
                // Ignore balloon notification failures on restricted desktops
            }
        }

        public void Dispose()
        {
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                _trayIcon = null;
            }
        }
    }
}
