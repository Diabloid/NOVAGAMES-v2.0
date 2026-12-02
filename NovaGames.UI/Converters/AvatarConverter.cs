using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.IO;
using System.Windows.Data;
using System.Windows.Media.Imaging;

namespace NovaGames.UI.Converters
{
    /// <summary>
    /// Конвертер URL/Base64 аватарки у кешований BitmapImage з обмеженням DecodePixelWidth,
    /// що усуває повторні HTTP-запити та мерехтіння при перемиканні вкладок.
    /// </summary>
    public class AvatarConverter : IValueConverter
    {
        private static readonly ConcurrentDictionary<string, BitmapImage> _cache = new(StringComparer.OrdinalIgnoreCase);

        private static string GetApiBaseUrl()
        {
            var config = App.AppHost?.Services.GetService<IConfiguration>();
            return (config?["ApiSettings:BaseUrl"] ?? "https://localhost:7232").TrimEnd('/');
        }

        public static void InvalidateCache(string? url = null)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                _cache.Clear();
                return;
            }

            _cache.TryRemove(url, out _);
        }

        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            string? url = value as string;
            if (string.IsNullOrWhiteSpace(url)) return null;

            if (_cache.TryGetValue(url, out var cachedBitmap))
            {
                return cachedBitmap;
            }

            try
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.DecodePixelWidth = 100;
                bitmap.CacheOption = BitmapCacheOption.OnLoad;

                if (url.StartsWith("/images/", StringComparison.OrdinalIgnoreCase))
                {
                    bitmap.UriSource = new Uri($"{GetApiBaseUrl()}{url}", UriKind.Absolute);
                }
                else if (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                {
                    bitmap.UriSource = new Uri(url, UriKind.Absolute);
                }
                else
                {
                    byte[] imageBytes = System.Convert.FromBase64String(url);
                    bitmap.StreamSource = new MemoryStream(imageBytes);
                }

                bitmap.EndInit();

                if (bitmap.IsDownloading)
                {
                    bitmap.DownloadCompleted += (_, _) =>
                    {
                        if (bitmap.CanFreeze) bitmap.Freeze();
                    };
                    bitmap.DownloadFailed += (_, _) => _cache.TryRemove(url, out _);
                }
                else if (bitmap.CanFreeze)
                {
                    bitmap.Freeze();
                }

                _cache[url] = bitmap;
                return bitmap;
            }
            catch
            {
                return null;
            }
        }

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotImplementedException();
    }
}
