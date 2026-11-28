using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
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
                string playerArguments = args.Length == 2 && args[0] == "-logFile"
                    ? "-logFile \"" + Path.GetFullPath(args[1]) + "\""
                    : string.Empty;
                using (Process player = Process.Start(new ProcessStartInfo
                {
                    FileName = Path.Combine(gameDirectory, "Casino.exe"),
                    WorkingDirectory = gameDirectory,
                    Arguments = playerArguments,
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
        if (IsReady(gameDirectory))
            return gameDirectory;

        // Only publish the version directory after its complete payload has been extracted.
        string stagingDirectory = Path.Combine(cacheRoot, ".unpack-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(stagingDirectory);
            payload.Position = 0;
            Extract(payload, stagingDirectory);
            if (!IsReady(stagingDirectory))
                throw new InvalidDataException("内置游戏文件不完整。");

            try
            {
                Directory.Move(stagingDirectory, gameDirectory);
            }
            catch (IOException)
            {
                if (!IsReady(gameDirectory))
                    throw;
            }
            return gameDirectory;
        }
        finally
        {
            DeleteStagingDirectory(cacheRoot, stagingDirectory);
        }
    }

    private static bool IsReady(string directory)
    {
        return File.Exists(Path.Combine(directory, "Casino.exe")) &&
            File.Exists(Path.Combine(directory, "UnityPlayer.dll")) &&
            File.Exists(Path.Combine(directory, "Casino_Data", "globalgamemanagers")) &&
            File.Exists(Path.Combine(directory, "Casino_Data", "Managed", "Casino.Core.dll")) &&
            File.Exists(Path.Combine(directory, "MonoBleedingEdge", "EmbedRuntime", "mono-2.0-bdwgc.dll"));
    }

    private static void Extract(Stream payload, string directory)
    {
        string prefix = Path.GetFullPath(directory) + Path.DirectorySeparatorChar;
        using (var archive = new ZipArchive(payload, ZipArchiveMode.Read, true))
        {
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
