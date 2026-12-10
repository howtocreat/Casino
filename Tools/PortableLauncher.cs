using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;

internal static class PortableLauncher
{
    private const string ResourceName = "Casino.Windows.zip";

    [STAThread]
    private static void Main(string[] args)
    {
        try
        {
            using (Stream payload = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName))
            {
                if (payload == null)
                    throw new InvalidDataException("内置游戏文件缺失。");

                string gameDirectory = PrepareGame(payload);
                using (Process player = Process.Start(new ProcessStartInfo
                {
                    FileName = Path.Combine(gameDirectory, "Casino.exe"),
                    WorkingDirectory = gameDirectory,
                    Arguments = PlayerArguments(args),
                    UseShellExecute = false
                }))
                {
                    if (player == null)
                        throw new InvalidOperationException("Windows 未能启动游戏进程。");
                }
            }
        }
        catch (Exception error)
        {
            MessageBox.Show("无法启动澳门雅局。\n\n" + error.Message, "澳门雅局",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static string PlayerArguments(string[] args)
    {
        var forwarded = new StringBuilder();
        for (int i = 0; i + 1 < args.Length; i++)
        {
            string value = args[i + 1];
            int slot;
            int width;
            int height;
            int port;
            if (args[i] == "-profile" && int.TryParse(value, out slot) && slot >= 1 && slot <= 8)
                forwarded.Append(" -profile ").Append(slot);
            else if (args[i] == "-logFile" && value.IndexOf('"') < 0)
                forwarded.Append(" -logFile \"").Append(Path.GetFullPath(value)).Append("\"");
            else if (args[i] == "-casino-smoke" &&
                (value == "menu" || value == "solo" || value == "lan-host" || value == "lan-guest" || value == "lan-direct"))
                forwarded.Append(" -casino-smoke ").Append(value);
            else if (args[i] == "-casino-lan-port" && int.TryParse(value, out port) && port > 0 && port <= 65535)
                forwarded.Append(" -casino-lan-port ").Append(port);
            else if (args[i] == "-casino-window" && TryWindow(value, out width, out height))
                forwarded.Append(" -casino-window ").Append(value)
                    .Append(" -screen-fullscreen 0 -screen-width ").Append(width).Append(" -screen-height ").Append(height);
            else
                continue;
            i++;
        }
        return forwarded.ToString();
    }

    private static bool TryWindow(string value, out int width, out int height)
    {
        width = height = 0;
        string[] parts = value.Split(',');
        int x;
        int y;
        return parts.Length == 4 && int.TryParse(parts[0], out x) && int.TryParse(parts[1], out y) &&
            int.TryParse(parts[2], out width) && int.TryParse(parts[3], out height) &&
            width >= 300 && height >= 300 && value.IndexOfAny(new[] { '"', ' ', '\t' }) < 0;
    }

    private static string PrepareGame(Stream payload)
    {
        string cacheRoot = Path.GetFullPath(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MacauTableLab", "CasinoPortable"));
        Directory.CreateDirectory(cacheRoot);

        string version;
        using (SHA256 hash = SHA256.Create())
            version = BitConverter.ToString(hash.ComputeHash(payload)).Replace("-", "").ToLowerInvariant();

        string gameDirectory = Path.Combine(cacheRoot, version);
        payload.Position = 0;
        using (var archive = new ZipArchive(payload, ZipArchiveMode.Read, true))
        using (var cacheLock = new Mutex(false, @"Local\MacauTableLab.CasinoPortable." + version))
        {
            bool ownsLock;
            try
            {
                ownsLock = cacheLock.WaitOne(TimeSpan.FromSeconds(30));
            }
            catch (AbandonedMutexException)
            {
                ownsLock = true;
            }
            if (!ownsLock)
                throw new IOException("游戏缓存正在准备，请稍后重新启动。");

            try
            {
                if (IsReady(archive, gameDirectory))
                    return gameDirectory;

                string stagingDirectory = Path.Combine(cacheRoot, ".unpack-" + Guid.NewGuid().ToString("N"));
                string previousDirectory = Path.Combine(cacheRoot, ".unpack-" + Guid.NewGuid().ToString("N"));
                try
                {
                    Directory.CreateDirectory(stagingDirectory);
                    Extract(archive, stagingDirectory);
                    if (!IsReady(archive, stagingDirectory))
                        throw new InvalidDataException("内置游戏文件不完整。");

                    if (Directory.Exists(gameDirectory))
                        Directory.Move(gameDirectory, previousDirectory);
                    Directory.Move(stagingDirectory, gameDirectory);
                    return gameDirectory;
                }
                finally
                {
                    DeleteStagingDirectory(cacheRoot, stagingDirectory);
                    DeleteStagingDirectory(cacheRoot, previousDirectory);
                }
            }
            finally
            {
                cacheLock.ReleaseMutex();
            }
        }
    }

    private static bool IsReady(ZipArchive archive, string directory)
    {
        foreach (ZipArchiveEntry entry in archive.Entries)
        {
            if (string.IsNullOrEmpty(entry.Name))
                continue;
            var file = new FileInfo(Path.Combine(directory, entry.FullName));
            if (!file.Exists || file.Length != entry.Length)
                return false;
        }
        return true;
    }

    private static void Extract(ZipArchive archive, string directory)
    {
        string prefix = Path.GetFullPath(directory) + Path.DirectorySeparatorChar;
        foreach (ZipArchiveEntry entry in archive.Entries)
        {
            string destination = Path.GetFullPath(Path.Combine(prefix, entry.FullName));
            if (!destination.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("内置游戏文件包含无效路径。");

            if (string.IsNullOrEmpty(entry.Name))
            {
                Directory.CreateDirectory(destination);
                continue;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(destination));
            using (Stream source = entry.Open())
            using (var target = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                source.CopyTo(target);
        }
    }

    private static void DeleteStagingDirectory(string cacheRoot, string stagingDirectory)
    {
        string path = Path.GetFullPath(stagingDirectory);
        if (!string.Equals(Path.GetDirectoryName(path), cacheRoot, StringComparison.OrdinalIgnoreCase) ||
            !Path.GetFileName(path).StartsWith(".unpack-", StringComparison.Ordinal) || !Directory.Exists(path))
            return;

        try
        {
            Directory.Delete(path, true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
