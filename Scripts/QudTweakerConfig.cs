using System;
using System.Globalization;
using System.IO;
using Newtonsoft.Json;

namespace QudTweaker
{
    internal sealed class QudTweakerConfigFile
    {
        public int SchemaVersion = 1;
        public double JournalChance = 0.20;
        public double ScrapChance = 0.40;
        public double JunkChance = 0.10;
        public double ExtraCommonChance = 0.10;
        public double ExtraRareChance = 0.01;
        public bool PreferUsefulJournals = true;
    }

    internal struct QudTweakerGarbageProbabilities
    {
        public readonly double Journal;
        public readonly double RawScrap;
        public readonly double RawJunk;
        public readonly double Scrap;
        public readonly double Junk;
        public readonly double Nothing;
        public readonly bool Normalized;

        public QudTweakerGarbageProbabilities(double journal, double rawScrap, double rawJunk, bool normalized)
        {
            Journal = journal;
            RawScrap = rawScrap;
            RawJunk = rawJunk;
            double sum = rawScrap + rawJunk;
            Scrap = normalized && sum > 0.0 ? rawScrap / sum : rawScrap;
            Junk = normalized && sum > 0.0 ? rawJunk / sum : rawJunk;
            Nothing = Math.Max(0.0, 1.0 - Scrap - Junk);
            Normalized = normalized;
        }
    }

    internal static class QudTweakerConfig
    {
        private static readonly object Sync = new object();
        private static QudTweakerConfigFile _current = new QudTweakerConfigFile();
        private static DateTime _lastWriteUtc = DateTime.MinValue;
        private static bool _loaded;

        // Extra-loot chances are read on every player kill, and the garbage chances on every
        // garbage roll while Options is unavailable. Checking the directory, existence and
        // write time on each read is wasted I/O, so a loaded generation is trusted for a
        // short interval; qudtweaker:reload still re-reads immediately.
        private const int RecheckIntervalMs = 1000;
        private static int _checkedAt;
        private static bool _checked;

        public static string FilePath => QudTweakerPaths.ConfigFile;

        public static double JournalChance => Snapshot().JournalChance;
        public static double ScrapChance => Snapshot().ScrapChance;
        public static double JunkChance => Snapshot().JunkChance;
        public static double ExtraCommonChance => Snapshot().ExtraCommonChance;
        public static double ExtraRareChance => Snapshot().ExtraRareChance;
        public static bool PreferUsefulJournals => Snapshot().PreferUsefulJournals;

        public static void EnsureLoaded()
        {
            lock (Sync)
            {
                try
                {
                    EnsureDefaultFile();
                    ReloadIfChangedLocked(force: !_loaded);
                }
                catch (Exception exception)
                {
                    RememberRejectedFileLocked();
                    QudTweakerLog.WarnOnce(
                        "config-initial-read",
                        "QudTweaker rejected the probability config and retained the last valid values (or safe defaults).",
                        exception);
                }
            }
        }

        public static bool Reload(out string message)
        {
            lock (Sync)
            {
                try
                {
                    EnsureDefaultFile();
                    ReloadIfChangedLocked(force: true);
                    QudTweakerGarbageProbabilities probabilities = QudTweakerOptions.GarbageProbabilities;
                    message = "Reloaded " + FilePath + Environment.NewLine
                        + "Live Game Options: Journal=" + Format(probabilities.Journal)
                        + ", raw Scrap=" + Format(probabilities.RawScrap)
                        + ", raw Junk=" + Format(probabilities.RawJunk)
                        + Environment.NewLine
                        + "Effective Scrap=" + Format(probabilities.Scrap)
                        + ", Junk=" + Format(probabilities.Junk)
                        + ", Nothing=" + Format(probabilities.Nothing)
                        + (probabilities.Normalized ? " (Scrap/Junk normalized)" : string.Empty)
                        + Environment.NewLine
                        + "Reloaded JSON-only settings: ExtraCommon=" + Format(_current.ExtraCommonChance)
                        + ", ExtraRare=" + Format(_current.ExtraRareChance)
                        + ", PreferUsefulJournals=" + _current.PreferUsefulJournals
                        + Environment.NewLine
                        + "The three garbage sliders are live and are not overwritten by reload.";
                    return true;
                }
                catch (Exception exception)
                {
                    RememberRejectedFileLocked();
                    message = "Could not reload QudTweaker config: " + exception.Message;
                    QudTweakerLog.Error(message, exception);
                    return false;
                }
            }
        }

        public static QudTweakerGarbageProbabilities GetGarbageProbabilities(
            double journalChance,
            double scrapChance,
            double junkChance)
        {
            bool normalized = scrapChance + junkChance > 1.0;
            QudTweakerGarbageProbabilities probabilities = new QudTweakerGarbageProbabilities(
                journalChance,
                scrapChance,
                junkChance,
                normalized);
            if (normalized)
            {
                QudTweakerLog.WarnOnce(
                    "garbage-options-normalized-" + Format(scrapChance) + "-" + Format(junkChance),
                    "Garbage Game Options Scrap + Junk exceeds 1. Raw values are Scrap="
                        + Format(scrapChance) + ", Junk=" + Format(junkChance)
                        + "; effective values are Scrap=" + Format(probabilities.Scrap)
                        + ", Junk=" + Format(probabilities.Junk) + ", Nothing=0.");
            }
            return probabilities;
        }

        private static QudTweakerConfigFile Snapshot()
        {
            lock (Sync)
            {
                if (_checked && _loaded && unchecked(Environment.TickCount - _checkedAt) < RecheckIntervalMs)
                {
                    return _current;
                }

                try
                {
                    EnsureDefaultFile();
                    ReloadIfChangedLocked(force: !_loaded);
                }
                catch (Exception exception)
                {
                    RememberRejectedFileLocked();
                    QudTweakerLog.WarnOnce("config-read", "Using safe QudTweaker probability defaults because the config could not be read.", exception);
                }
                _checkedAt = Environment.TickCount;
                _checked = true;
                return _current;
            }
        }

        private static void EnsureDefaultFile()
        {
            QudTweakerPaths.EnsureDirectories();
            if (File.Exists(FilePath))
            {
                return;
            }

            if (File.Exists(QudTweakerPaths.PackagedConfigFile))
            {
                File.Copy(QudTweakerPaths.PackagedConfigFile, FilePath, overwrite: false);
                return;
            }

            string json = JsonConvert.SerializeObject(new QudTweakerConfigFile(), Formatting.Indented) + Environment.NewLine;
            File.WriteAllText(FilePath, json);
        }

        private static void ReloadIfChangedLocked(bool force)
        {
            DateTime writeTime = File.GetLastWriteTimeUtc(FilePath);
            if (!force && _loaded && writeTime == _lastWriteUtc)
            {
                return;
            }

            string json = File.ReadAllText(FilePath);
            QudTweakerConfigFile parsed = JsonConvert.DeserializeObject<QudTweakerConfigFile>(json);
            if (parsed == null)
            {
                throw new InvalidDataException("GlobalConfig.json contains no object.");
            }
            if (parsed.SchemaVersion != 1)
            {
                throw new InvalidDataException("Unsupported SchemaVersion " + parsed.SchemaVersion + "; expected 1.");
            }

            parsed.JournalChance = ValidateProbability("JournalChance", parsed.JournalChance);
            parsed.ScrapChance = ValidateProbability("ScrapChance", parsed.ScrapChance);
            parsed.JunkChance = ValidateProbability("JunkChance", parsed.JunkChance);
            parsed.ExtraCommonChance = ValidateProbability("ExtraCommonChance", parsed.ExtraCommonChance);
            parsed.ExtraRareChance = ValidateProbability("ExtraRareChance", parsed.ExtraRareChance);

            _current = parsed;
            _lastWriteUtc = writeTime;
            _loaded = true;

        }

        private static double ValidateProbability(string name, double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || value < 0.0 || value > 1.0)
            {
                throw new InvalidDataException(name + " must be a finite decimal from 0 to 1.");
            }
            return value;
        }

        private static void RememberRejectedFileLocked()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    _lastWriteUtc = File.GetLastWriteTimeUtc(FilePath);
                }
            }
            catch
            {
            }
            _loaded = true;
        }

        private static string Format(double value)
        {
            return value.ToString("0.####", CultureInfo.InvariantCulture);
        }
    }
}
