using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;

// The executable and the two notices are bundled at build time. Each running
// instance owns only its own scratch directory and never searches PATH.
sealed class BundledFFmpeg : IDisposable {
    const string Expected = "ED8F66CB877087A96F5BBB40A2944F0E764F2AD8870D5CB647360D912E62BC07";
    string folder;
    FileStream readLock;
    public string FileName { get; private set; }

    public BundledFFmpeg() {
        folder = Path.Combine(Path.GetTempPath(), "WaveBox-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        FileName = Path.Combine(folder, "ffmpeg.exe");
        try {
            using (var resource = Assembly.GetExecutingAssembly().GetManifestResourceStream("ffmpeg.gz")) {
                if (resource == null) throw new InvalidDataException("Встроенный FFmpeg не найден.");
                using (var data = new GZipStream(resource, CompressionMode.Decompress))
                using (var output = new FileStream(FileName, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    data.CopyTo(output);
            }
            readLock = File.Open(FileName, FileMode.Open, FileAccess.Read, FileShare.Read);
            using (var sha = SHA256.Create()) {
                string digest = BitConverter.ToString(sha.ComputeHash(readLock)).Replace("-", "");
                if (digest != Expected) throw new InvalidDataException("Не совпала контрольная сумма FFmpeg.");
            }
        } catch {
            Dispose();
            throw;
        }
    }

    public void Dispose() {
        if (readLock != null) { readLock.Dispose(); readLock = null; }
        for (int i = 0; i < 5 && folder != null; i++) {
            try {
                File.Delete(FileName);
                Directory.Delete(folder, false);
                folder = null;
            } catch (IOException) { Thread.Sleep(100); }
              catch (UnauthorizedAccessException) { Thread.Sleep(100); }
        }
    }
}
