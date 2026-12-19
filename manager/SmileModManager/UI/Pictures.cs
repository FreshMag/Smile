using System;
using System.IO;
using System.Windows.Media.Imaging;
using SmileModManager.Core;

namespace SmileModManager.UI
{
    internal static class Pictures
    {
        private const long MaxPixels = 50L * 1000 * 1000;

        /// <summary>Reads one of a mod's images; null if it is damaged or oversized.</summary>
        public static BitmapSource Load(IModFiles files, string path, int maxWidth)
        {
            if (path == null) return null;
            try
            {
                var bytes = files.Read(path);
                // Dimensions first: a small file can declare a huge image.
                var frame = BitmapDecoder.Create(new MemoryStream(bytes), BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None).Frames[0];
                if ((long)frame.PixelWidth * frame.PixelHeight > MaxPixels) return null;
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
                if (frame.PixelWidth > maxWidth) image.DecodePixelWidth = maxWidth;
                image.StreamSource = new MemoryStream(bytes);
                image.EndInit();
                image.Freeze();
                return image;
            }
            catch (Exception e) when (e is NotSupportedException || e is IOException || e is InvalidDataException || e is ArgumentException
                || e is OverflowException || e is UnauthorizedAccessException || e is System.Runtime.InteropServices.COMException)
            {
                return null;
            }
        }
    }
}
