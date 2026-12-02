using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;

namespace SCOToolBox
{
    /// <summary>
    /// Loads and looks up cross-version Global Variable ID mappings from Data\Globals.txt,
    /// and detects a script's version from its 4-byte code signature (SCO.signature).
    ///
    /// Data\Globals.txt format (CSV, header optional, // starts a comment line):
    ///     IV,TLAD,TBoGT,TLADDebug
    ///     91,94,120,94
    ///     100,103,129,?
    ///
    /// Each row represents the SAME logical global slot as it appears in each of the
    /// four script versions. Fill this file in with your own verified offsets -
    /// the example rows above are placeholders, not real game data.
    ///
    /// Use a bare ? in any column for a value you don't know yet. A row is still
    /// loaded as long as at least one column has a real number - the ? columns
    /// just mean "leave this alone": converting FROM a ? column can't match
    /// anything (there's no known value to search for), and converting TO a ?
    /// column is deliberately skipped (reported as "skipped" by the converter)
    /// instead of guessing.
    /// </summary>
    public static class Globals
    {
        public const string VersionIV = "IV";
        public const string VersionTLAD = "TLAD";
        public const string VersionTBoGT = "TBoGT";
        public const string VersionTLADDebug = "TLAD Debug";

        // Each entry is [IV, TLAD, TBoGT, TLADDebug]. A null element means that
        // column was "?" (unknown) for this row.
        private static List<int?[]> rows = null;

        private static void Load()
        {
            if (rows != null) return;
            rows = new List<int?[]>();

            string path = Application.StartupPath + "\\Data\\Globals.txt";
            if (!File.Exists(path)) return;

            bool sawDataRow = false;

            foreach (string raw in File.ReadAllLines(path))
            {
                string line = raw.Trim();
                if (line == "" || line.StartsWith("//")) continue;

                // Skip a header row like "IV,TLAD,TBoGT,TLADDebug" if present, but only
                // once, and only before any real data row has been seen.
                if (!sawDataRow && line.Replace(" ", "").ToUpper() == "IV,TLAD,TBOGT,TLADDEBUG")
                {
                    continue;
                }

                string[] parts = line.Split(',');
                if (parts.Length != 4) continue;

                int?[] vals = new int?[4];
                bool rowValid = true;
                for (int i = 0; i < 4; i++)
                {
                    string cell = parts[i].Trim();
                    if (cell == "?")
                    {
                        vals[i] = null; // deliberately unknown - never treat as a match or a target
                        continue;
                    }
                    int parsedVal;
                    if (!int.TryParse(cell, out parsedVal))
                    {
                        rowValid = false; // not a number and not "?" - malformed row, skip it entirely
                        break;
                    }
                    vals[i] = parsedVal;
                }
                if (!rowValid) continue;

                rows.Add(vals);
                sawDataRow = true;
            }
        }

        private static int ColumnIndex(string version)
        {
            if (version == null) return -1;
            switch (version.Replace(" ", "").ToUpper())
            {
                case "IV": return 0;
                case "TLAD": return 1;
                case "TBOGT": return 2;
                case "TLADDEBUG": return 3;
                default: return -1;
            }
        }

        /// <summary>
        /// Converts a global variable ID from one version to another using Data\Globals.txt.
        /// Returns null (caller should leave the value untouched) if: no row's fromVersion
        /// column matches this value, or the matching row's toVersion column is "?" (marked
        /// as deliberately unknown in Globals.txt).
        /// </summary>
        public static int? Convert(int value, string fromVersion, string toVersion)
        {
            Load();

            int fromCol = ColumnIndex(fromVersion);
            int toCol = ColumnIndex(toVersion);
            if (fromCol == -1 || toCol == -1) return null;
            if (fromCol == toCol) return value;

            foreach (int?[] row in rows)
            {
                if (row[fromCol].HasValue && row[fromCol].Value == value)
                {
                    return row[toCol]; // null if that column is "?" - caller treats that as "skip"
                }
            }
            return null;
        }

        /// <summary>Number of mapping rows currently loaded from Data\Globals.txt.</summary>
        public static int RowCount { get { Load(); return rows.Count; } }

        /// <summary>
        /// Detects the script version (IV / TLAD / TBoGT / TLAD Debug) from the 4-byte code
        /// signature, matching the same hex values clsSCO.getSignature() already recognizes.
        /// Returns null for the shared "00000000" signature or any unrecognized value,
        /// since those can't be mapped to a single version automatically.
        /// </summary>
        public static string DetectVersion(byte[] signature)
        {
            if (signature == null || signature.Length < 4) return null;

            string hex = BitConverter.ToString(signature, 0, 4).Replace("-", "").ToUpper();

            switch (hex)
            {
                case "0044207E":
                case "1CE6D17D":
                    return VersionIV;

                case "3FA5FA2D":
                case "9521CD2D":
                    return VersionTLAD;

                case "2E34A64E":
                    return VersionTLADDebug;

                case "4AA44B39":
                case "4275E738":
                case "F477883B":
                case "11248B3A":
                    return VersionTBoGT;

                default:
                    // "00000000" (GTAIV/EFLC Common) or an unknown signature - can't auto-detect.
                    return null;
            }
        }
    }
}