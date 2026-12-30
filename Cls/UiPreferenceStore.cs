using System;
using System.IO;
using System.Text;

namespace Weigh_Chemical_LVL.Cls
{
    public enum UiMode
    {
        Modern = 0,
        Classic = 1
    }

    public static class UiPreferenceStore
    {
        private const string ConfigFileName = "ui_mode.cfg";
        private const string AppFolderName = "Weigh_Chemical_LVL";

        public static string PrimaryConfigPath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ConfigFileName); }
        }

        public static string FallbackConfigPath
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    AppFolderName,
                    ConfigFileName);
            }
        }

        public static UiMode Load()
        {
            return Load(PrimaryConfigPath, FallbackConfigPath);
        }

        public static UiMode Load(string primaryPath, string fallbackPath)
        {
            UiMode primaryMode;
            DateTime primaryUtc;
            bool hasPrimary = TryReadMode(primaryPath, out primaryMode, out primaryUtc);

            UiMode fallbackMode;
            DateTime fallbackUtc;
            bool hasFallback = TryReadMode(fallbackPath, out fallbackMode, out fallbackUtc);

            if (hasFallback && hasPrimary)
                return fallbackUtc >= primaryUtc ? fallbackMode : primaryMode;

            if (hasFallback)
                return fallbackMode;

            if (hasPrimary)
                return primaryMode;

            return UiMode.Modern;
        }

        public static void Save(UiMode mode)
        {
            Save(mode, PrimaryConfigPath, FallbackConfigPath);
        }

        public static void Save(UiMode mode, string primaryPath, string fallbackPath)
        {
            string value = mode == UiMode.Classic ? "Classic" : "Modern";

            if (!string.IsNullOrWhiteSpace(primaryPath))
            {
                try
                {
                    WriteConfigFile(primaryPath, value);
                    TryDeleteStaleFallback(primaryPath, fallbackPath);
                    return;
                }
                catch (UnauthorizedAccessException)
                {
                    // Fall back to LocalApplicationData when application directory is read-only.
                }
                catch (IOException)
                {
                    // Fall back to LocalApplicationData when primary path is unavailable or locked.
                }
            }

            if (string.IsNullOrWhiteSpace(fallbackPath))
                throw new IOException("Both primary and fallback UI preference paths are invalid.");

            WriteConfigFile(fallbackPath, value);
        }

        private static bool TryReadMode(string path, out UiMode mode, out DateTime lastWriteUtc)
        {
            mode = UiMode.Modern;
            lastWriteUtc = DateTime.MinValue;
            if (string.IsNullOrWhiteSpace(path))
                return false;

            try
            {
                if (!File.Exists(path))
                    return false;

                string raw = File.ReadAllText(path, Encoding.UTF8);
                if (!TryParseMode(raw, out mode))
                    return false;

                lastWriteUtc = File.GetLastWriteTimeUtc(path);
                return true;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
            catch (IOException)
            {
                return false;
            }
        }

        private static void TryDeleteStaleFallback(string primaryPath, string fallbackPath)
        {
            if (string.IsNullOrWhiteSpace(fallbackPath))
                return;

            try
            {
                if (!string.IsNullOrWhiteSpace(primaryPath))
                {
                    string fullPrimary = Path.GetFullPath(primaryPath);
                    string fullFallback = Path.GetFullPath(fallbackPath);
                    if (string.Equals(fullPrimary, fullFallback, StringComparison.OrdinalIgnoreCase))
                        return;
                }

                if (File.Exists(fallbackPath))
                    File.Delete(fallbackPath);
            }
            catch (UnauthorizedAccessException)
            {
                // Best-effort cleanup only.
            }
            catch (IOException)
            {
                // Best-effort cleanup only.
            }
            catch (ArgumentException)
            {
                // Best-effort cleanup only.
            }
        }

        private static bool TryParseMode(string raw, out UiMode mode)
        {
            mode = UiMode.Modern;
            if (string.IsNullOrWhiteSpace(raw))
                return false;

            string trimmed = raw.Trim();
            if (string.Equals(trimmed, "Modern", StringComparison.OrdinalIgnoreCase))
            {
                mode = UiMode.Modern;
                return true;
            }

            if (string.Equals(trimmed, "Classic", StringComparison.OrdinalIgnoreCase))
            {
                mode = UiMode.Classic;
                return true;
            }

            return false;
        }

        private static void WriteConfigFile(string path, string content)
        {
            string directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(directory) && !Directory.Exists(directory))
                Directory.CreateDirectory(directory);

            File.WriteAllText(path, content, Encoding.UTF8);
        }
    }
}
