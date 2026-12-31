using System.Collections.Generic;

namespace YouTubeShortsDownloader.Services
{
    public static class LocalizationService
    {
        private static readonly Dictionary<string, string> En = new Dictionary<string, string>
        {
            ["AppTitle"] = "Universal Video Downloader",
            ["HeaderSubtitle"] = "YouTube, TikTok, Instagram, Facebook & 1,000+ sites • 4K / 1080p MP4 & MP3",
            ["LangToggle"] = "සිංහල",
            ["ThemeDark"] = "Dark",
            ["ThemeLight"] = "Light",
            ["NotifyOn"] = "Alerts ON",
            ["NotifyOff"] = "Muted",

            ["UrlLabel"] = "VIDEO URL (ANY WEBSITE)",
            ["UrlHintDefault"] = "Auto-clipboard ON • Copy any video link & click here",
            ["UrlHintValid"] = "Valid video link detected",
            ["UrlHintInvalid"] = "Enter any valid http:// or https:// video link",
            ["UrlPlaceholder"] = "Paste any video link (YouTube, TikTok, Instagram, Facebook, X...)",
            ["Clear"] = "Clear",
            ["Paste"] = "Paste",
            ["GetResolutions"] = "Get Resolutions",
            ["WebDetect"] = "Web Detect",
            ["Fetching"] = "Fetching...",

            ["NoVideo"] = "NO VIDEO",
            ["BadgeShort"] = "SHORT",
            ["BadgeVideo"] = "VIDEO",
            ["PreviewPlaceholderTitle"] = "Preview will appear here",
            ["PreviewPlaceholderChannel"] = "Copy a link & click anywhere to auto-fetch.",
            ["ChannelPrefix"] = "Channel: ",

            ["SelectQuality"] = "SELECT QUALITY & FORMAT",
            ["FormatHintIdle"] = "↑ / ↓ or click",
            ["Step1"] = "1. Fetch",
            ["Step2"] = "2. Download",
            ["Step3"] = "3. Merge",
            ["Step4"] = "4. Saved",

            ["ColQuality"] = "QUALITY",
            ["ColTier"] = "TIER",
            ["ColResolution"] = "RESOLUTION",
            ["ColSize"] = "SIZE",
            ["ColFormat"] = "FORMAT",

            ["EmptyTitle"] = "No video loaded yet",
            ["EmptySubtitle"] = "Copy any video URL (YouTube, TikTok, IG, FB...) and click this window.",

            ["SaveTo"] = "SAVE TO",
            ["Browse"] = "Browse...",
            ["OpenFolder"] = "Open Folder",
            ["PlayVideo"] = "Play Video",
            ["DownloadSelected"] = "Download Selected",
            ["DownloadingBtn"] = "Downloading...",
            ["Cancel"] = "Cancel",

            ["StatusReady"] = "Ready — paste or copy any video link from any website.",
            ["StatusClipboardEmpty"] = "Clipboard is empty.",
            ["StatusClipboardErr"] = "Could not read clipboard.",
            ["StatusMissingUrl"] = "Please paste a video URL first.",
            ["StatusFetching"] = "Fetching video details and resolutions...",
            ["StatusOpeningSniffer"] = "Direct extract unsupported — opening Built-in Web Video Detector...",
            ["StatusSniffCancelled"] = "No web stream selected.",
            ["StatusSelectPrompt"] = "Select your preferred quality and click Download Selected.",
            ["StatusFetchCancelled"] = "Fetch cancelled.",
            ["StatusFetchFailed"] = "Failed to fetch video info.",
            ["StatusNoSelection"] = "Please select a resolution to download.",
            ["StatusStarting"] = "Starting download...",
            ["StatusMerging"] = "Merging video and audio with FFmpeg...",
            ["StatusSavedPrefix"] = "Saved: ",
            ["StatusDownloadCancelled"] = "Download cancelled.",
            ["StatusDownloadFailed"] = "Download failed.",
            ["StatusCancelling"] = "Cancelling...",

            ["NotifyCompleteTitle"] = "Download Complete",
            ["NotifyCompleteBody"] = "Saved: {0} (Click to open)",
        };

        private static readonly Dictionary<string, string> Si = new Dictionary<string, string>
        {
            ["AppTitle"] = "Universal Video Downloader",
            ["HeaderSubtitle"] = "YouTube, TikTok, Instagram, Facebook ඇතුළු ඕනෑම වෙබ් අඩවියකින් Video බාගත කරන්න",
            ["LangToggle"] = "English",
            ["ThemeDark"] = "අඳුරු",
            ["ThemeLight"] = "ආලෝක",
            ["NotifyOn"] = "ශබ්ද ON",
            ["NotifyOff"] = "Mute",

            ["UrlLabel"] = "වීඩියෝ සබැඳිය (ඕනෑම වෙබ් අඩවියක්)",
            ["UrlHintDefault"] = "Auto-clipboard ON • ඕනෑම video link එකක් copy කර App එකට click කරන්න",
            ["UrlHintValid"] = "නිවැරදි වීඩියෝ සබැඳියක් හඳුනාගත්තා",
            ["UrlHintInvalid"] = "නිවැරදි http:// හෝ https:// video link එකක් දෙන්න",
            ["UrlPlaceholder"] = "ඕනෑම video link එකක් paste කරන්න (YouTube, TikTok, IG, FB...)",
            ["Clear"] = "මකන්න",
            ["Paste"] = "Paste",
            ["GetResolutions"] = "Resolutions ගන්න",
            ["WebDetect"] = "Web Detect",
            ["Fetching"] = "සොයමින්...",

            ["NoVideo"] = "වීඩියෝ නැත",
            ["BadgeShort"] = "SHORT",
            ["BadgeVideo"] = "VIDEO",
            ["PreviewPlaceholderTitle"] = "වීඩියෝ විස්තර මෙතන පෙන්වයි",
            ["PreviewPlaceholderChannel"] = "Link එක copy කර App එකේ ඕනෑම තැනක click කරන්න.",
            ["ChannelPrefix"] = "නාලිකාව: ",

            ["SelectQuality"] = "ගුණාත්මකභාවය සහ FORMAT තෝරන්න",
            ["FormatHintIdle"] = "↑ / ↓ හෝ click කරන්න",
            ["Step1"] = "1. සෙවීම",
            ["Step2"] = "2. බාගත",
            ["Step3"] = "3. සැකසීම",
            ["Step4"] = "4. සුරැකුණා",

            ["ColQuality"] = "ගුණාත්මක",
            ["ColTier"] = "මට්ටම",
            ["ColResolution"] = "විභේදනය",
            ["ColSize"] = "ප්‍රමාණය",
            ["ColFormat"] = "වර්ගය",

            ["EmptyTitle"] = "තවම වීඩියෝවක් load කර නැත",
            ["EmptySubtitle"] = "ඕනෑම video link එකක් copy කර මේ window එකේ click කරන්න.",

            ["SaveTo"] = "සුරකින්නේ",
            ["Browse"] = "තෝරන්න...",
            ["OpenFolder"] = "Folder අරින්න",
            ["PlayVideo"] = "වීඩියෝ බලන්න",
            ["DownloadSelected"] = "බාගත කරන්න",
            ["DownloadingBtn"] = "බාගත වෙමින්...",
            ["Cancel"] = "නවතන්න",

            ["StatusReady"] = "සූදානම් — ඕනෑම වෙබ් අඩවියක video link එකක් copy කර මෙතන click කරන්න.",
            ["StatusClipboardEmpty"] = "Clipboard එක හිස්ය.",
            ["StatusClipboardErr"] = "Clipboard එක කියවීමට නොහැකි විය.",
            ["StatusMissingUrl"] = "කරුණාකර පළමුව video link එකක් දෙන්න.",
            ["StatusFetching"] = "වීඩියෝ විස්තර සහ resolutions ලබාගනිමින්...",
            ["StatusOpeningSniffer"] = "Web Video Detector මගින් video stream එක සොයමින්...",
            ["StatusSniffCancelled"] = "Video stream එකක් තෝරා නොගන්නා ලදී.",
            ["StatusSelectPrompt"] = "කැමති resolution එක තෝරා 'බාගත කරන්න' click කරන්න.",
            ["StatusFetchCancelled"] = "සෙවීම නවතා දමන ලදී.",
            ["StatusFetchFailed"] = "වීඩියෝ විස්තර ලබාගැනීමට නොහැකි විය.",
            ["StatusNoSelection"] = "කරුණාකර resolution එකක් තෝරන්න.",
            ["StatusStarting"] = "බාගත කිරීම ආරම්භ වෙමින්...",
            ["StatusMerging"] = "FFmpeg මගින් video සහ audio එකතු කරමින්...",
            ["StatusSavedPrefix"] = "සුරකින ලදී: ",
            ["StatusDownloadCancelled"] = "බාගත කිරීම නවතා දමන ලදී.",
            ["StatusDownloadFailed"] = "බාගත කිරීම අසාර්ථක විය.",
            ["StatusCancelling"] = "නවතමින් පවතී...",

            ["NotifyCompleteTitle"] = "බාගත කිරීම අවසන්",
            ["NotifyCompleteBody"] = "සුරැකුණා: {0} (බලන්න click කරන්න)",
        };

        public static string Get(string lang, string key)
        {
            var dict = lang == "si" ? Si : En;
            if (dict.TryGetValue(key, out var val))
                return val;
            return En.TryGetValue(key, out var fallback) ? fallback : key;
        }
    }
}
