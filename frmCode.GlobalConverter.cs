using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows.Forms;

namespace SCOToolBox
{
    // frmCode is already declared "partial class frmCode : Form" in frmCode.cs,
    // so this file just adds the Global Variable version-converter feature to it
    // without touching the original file's contents (aside from one call you add
    // to frmCode_Load - see setupGlobalVersionConverterUI() below).
    public partial class frmCode
    {
        private ToolStripComboBox toolStripComboBoxGlobalVersion;
        private ToolStripButton toolStripButtonConvertGlobals;
        private ToolStripButton toolStripButtonUndoConvertGlobals;
        private ToolStripButton toolStripButtonRedoConvertGlobals;

        // One entry per undoable action: the editor's full text at that point.
        private class ConvertSnapshot
        {
            public string Text;
        }

        private Stack<ConvertSnapshot> globalConvertUndoStack = new Stack<ConvertSnapshot>();
        private Stack<ConvertSnapshot> globalConvertRedoStack = new Stack<ConvertSnapshot>();

        // True only right after a convert/undo-convert/redo-convert action, and reset
        // to false the moment the user types anything. This is what lets a plain
        // Ctrl+Z "just work" for undoing a conversion, while not hijacking Ctrl+Z for
        // anything else.
        private bool lastActionWasGlobalConvert = false;

        /// <summary>
        /// Call this once from frmCode_Load (see instructions) to add the
        /// "Convert Globals to:" dropdown + buttons to the code editor toolbar
        /// and wire up the Ctrl+Z / Ctrl+Y handling for this feature.
        /// </summary>
        private void setupGlobalVersionConverterUI()
        {
            if (toolStripComboBoxGlobalVersion != null) return; // already set up

            ToolStripLabel label = new ToolStripLabel("Convert Globals to:");

            toolStripComboBoxGlobalVersion = new ToolStripComboBox();
            toolStripComboBoxGlobalVersion.DropDownStyle = ComboBoxStyle.DropDownList;
            toolStripComboBoxGlobalVersion.Items.AddRange(new string[] {
                Globals.VersionIV, Globals.VersionTLAD, Globals.VersionTBoGT, Globals.VersionTLADDebug
            });
            toolStripComboBoxGlobalVersion.Width = 90;

            toolStripButtonConvertGlobals = new ToolStripButton("Convert");
            toolStripButtonConvertGlobals.Click += toolStripButtonConvertGlobals_Click;

            toolStripButtonUndoConvertGlobals = new ToolStripButton("Undo Convert");
            toolStripButtonUndoConvertGlobals.Enabled = false;
            toolStripButtonUndoConvertGlobals.Click += (s, e) => undoGlobalConvert();

            toolStripButtonRedoConvertGlobals = new ToolStripButton("Redo Convert");
            toolStripButtonRedoConvertGlobals.Enabled = false;
            toolStripButtonRedoConvertGlobals.Click += (s, e) => redoGlobalConvert();

            toolStrip.Items.Add(new ToolStripSeparator());
            toolStrip.Items.Add(label);
            toolStrip.Items.Add(toolStripComboBoxGlobalVersion);
            toolStrip.Items.Add(toolStripButtonConvertGlobals);
            toolStrip.Items.Add(toolStripButtonUndoConvertGlobals);
            toolStrip.Items.Add(toolStripButtonRedoConvertGlobals);

            // Typing still "spends" the special Ctrl+Z/Ctrl+Y behavior for this feature
            // (see ProcessCmdKey below), so a plain Ctrl+Z after you've typed something
            // goes back to normal editor undo instead of the conversion.
            syntaxBoxControl.KeyPress += (s, e) => { lastActionWasGlobalConvert = false; };
            richTextBox.KeyPress += (s, e) => { lastActionWasGlobalConvert = false; };
        }

        // Intercepts Ctrl+Z / Ctrl+Y (and Ctrl+Shift+Z as an alternate redo) at the
        // form level, but only while lastActionWasGlobalConvert is true. Otherwise
        // it falls through to base.ProcessCmdKey exactly as before, so the editor's
        // own native undo/redo for regular typing is completely unaffected.
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (lastActionWasGlobalConvert)
            {
                if (keyData == (Keys.Control | Keys.Z))
                {
                    undoGlobalConvert();
                    return true;
                }
                if (keyData == (Keys.Control | Keys.Y) || keyData == (Keys.Control | Keys.Shift | Keys.Z))
                {
                    redoGlobalConvert();
                    return true;
                }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private string getEditorText()
        {
            return syntaxBoxControl.Visible ? syntaxBoxControl.Document.Text : richTextBox.Text;
        }

        private void setEditorText(string text)
        {
            if (syntaxBoxControl.Visible) syntaxBoxControl.Document.Text = text;
            else richTextBox.Text = text;
        }

        private void refreshConvertUndoRedoButtons()
        {
            toolStripButtonUndoConvertGlobals.Enabled = (globalConvertUndoStack.Count > 0);
            toolStripButtonRedoConvertGlobals.Enabled = (globalConvertRedoStack.Count > 0);
        }

        // --- Undo / redo ---------------------------------------------------------

        private void undoGlobalConvert()
        {
            if (globalConvertUndoStack.Count == 0) { lastActionWasGlobalConvert = false; return; }

            globalConvertRedoStack.Push(new ConvertSnapshot { Text = getEditorText() });

            ConvertSnapshot restore = globalConvertUndoStack.Pop();
            setEditorText(restore.Text);

            // Deliberately false: a second Ctrl+Z now should defer to the editor's
            // own normal undo history rather than chaining further conversion-undos.
            lastActionWasGlobalConvert = false;
            refreshConvertUndoRedoButtons();
        }

        private void redoGlobalConvert()
        {
            if (globalConvertRedoStack.Count == 0) return;

            globalConvertUndoStack.Push(new ConvertSnapshot { Text = getEditorText() });

            ConvertSnapshot restore = globalConvertRedoStack.Pop();
            setEditorText(restore.Text);

            lastActionWasGlobalConvert = true; // so an immediate Ctrl+Z re-undoes it
            refreshConvertUndoRedoButtons();
        }

        // --- Conversion ------------------------------------------------------------

        private void toolStripButtonConvertGlobals_Click(object sender, EventArgs e)
        {
            if (toolStripComboBoxGlobalVersion.SelectedItem == null)
            {
                MessageBox.Show("Please select a target script version first.", "Convert Global Variables", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string targetVersion = toolStripComboBoxGlobalVersion.SelectedItem.ToString();
            string sourceVersion = Globals.DetectVersion(SCO.signature);

            if (sourceVersion == null)
            {
                MessageBox.Show("Could not automatically determine this script's current version from its signature (it may be the shared \"Common\" signature, or unrecognized).\n\nGlobal variable conversion was cancelled.", "Convert Global Variables", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            if (sourceVersion == targetVersion)
            {
                MessageBox.Show("This script's signature already identifies it as " + sourceVersion + ". Nothing to convert.", "Convert Global Variables", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            int converted = 0;
            int skipped = 0;

            // Snapshot the current text so this whole conversion is one undoable step.
            ConvertSnapshot before = new ConvertSnapshot { Text = getEditorText() };

            if (syntaxBoxControl.Visible)
            {
                for (int i = 0; i < syntaxBoxControl.Document.Count; i++)
                {
                    string line = syntaxBoxControl.Document[i].Text;
                    if (isGlobalPushLine(line.Trim()) && nextLineIsGlobalVarSyntax(i))
                    {
                        string result = convertPushLine(line, sourceVersion, targetVersion, ref converted, ref skipped);
                        if (result != null)
                        {
                            syntaxBoxControl.Document[i].Text = result;
                        }
                    }
                }
            }
            else
            {
                string[] lines = richTextBox.Lines;
                for (int i = 0; i < lines.Length; i++)
                {
                    if (isGlobalPushLine(lines[i].Trim()) && nextLineIsGlobalVarLines(lines, i))
                    {
                        string result = convertPushLine(lines[i], sourceVersion, targetVersion, ref converted, ref skipped);
                        if (result != null)
                        {
                            lines[i] = result;
                        }
                    }
                }
                richTextBox.Lines = lines;
            }

            if (converted > 0)
            {
                globalConvertUndoStack.Push(before);
                globalConvertRedoStack.Clear();
                lastActionWasGlobalConvert = true;
                refreshConvertUndoRedoButtons();
            }

            MessageBox.Show(
                "Global variable conversion complete (" + sourceVersion + " -> " + targetVersion + ").\n\n" +
                "Converted: " + converted + "\n" +
                "Skipped (no mapping found, or unresolvable Push name): " + skipped +
                (converted > 0 ? "\n\nPress Ctrl+Z to undo this conversion." : ""),
                "Convert Global Variables", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        // A candidate line is either the 16-bit "PushS n" or the 32-bit "Push n"/"Push <name>".
        // Note "Push " (with the trailing space) does NOT match "PushF " or "PushString ",
        // since their 5th character isn't a space - so there's no ambiguity with those opcodes.
        private bool isGlobalPushLine(string trimmedLine)
        {
            return trimmedLine.StartsWith("PushS ") || trimmedLine.StartsWith("Push ");
        }

        // Looks ahead (skipping blank lines and ":Label" bookmark lines) for the
        // next real instruction and returns true if it's "GlobalVar" - Advanced editor version.
        private bool nextLineIsGlobalVarSyntax(int index)
        {
            for (int j = index + 1; j < syntaxBoxControl.Document.Count; j++)
            {
                string t = syntaxBoxControl.Document[j].Text.Trim();
                if (t == "" || t.StartsWith(":")) continue;
                return (t == "GlobalVar");
            }
            return false;
        }

        // Same lookahead, for the basic (richTextBox) editor.
        private bool nextLineIsGlobalVarLines(string[] lines, int index)
        {
            for (int j = index + 1; j < lines.Length; j++)
            {
                string t = lines[j].Trim();
                if (t == "" || t.StartsWith(":")) continue;
                return (t == "GlobalVar");
            }
            return false;
        }

        // Rewrites a single "PushS <n>" or "Push <n/name>" line's value using the Globals
        // mapping table, then picks the smallest instruction that fits the *converted* value:
        //   - PushS, if the new value fits in a signed 16-bit range (-32768..32767)
        //   - Push,  otherwise - using SCO.getPushDisplay() so a known friendly name from
        //            Data\PushNames.txt is shown instead of a raw 0x hex value when possible.
        // Preserves leading whitespace. Returns null (and increments skipped) if the source
        // value can't be resolved, or no mapping exists for it in Data\Globals.txt.
        private string convertPushLine(string originalLine, string fromVersion, string toVersion, ref int converted, ref int skipped)
        {
            string trimmed = originalLine.Trim();
            int leading = originalLine.Length - originalLine.TrimStart().Length;
            string prefix = originalLine.Substring(0, leading);

            int sourceValue;

            if (trimmed.StartsWith("PushS "))
            {
                short s;
                if (!short.TryParse(trimmed.Substring(6).Trim(), out s))
                {
                    skipped++;
                    return null;
                }
                sourceValue = s;
            }
            else if (trimmed.StartsWith("Push "))
            {
                string valuePart = trimmed.Substring(5).Trim();
                string hex = valuePart.StartsWith("0x") ? valuePart.Substring(2) : SCO.getPushHashByName(valuePart);

                if (hex == "UNKNOWN")
                {
                    // A friendly Push name with no known numeric value in Data\PushNames.txt -
                    // we can't safely know what it's actually worth, so leave it alone.
                    skipped++;
                    return null;
                }

                uint u;
                if (!uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out u))
                {
                    skipped++;
                    return null;
                }
                sourceValue = unchecked((int)u);
            }
            else
            {
                skipped++;
                return null;
            }

            int? newVal = Globals.Convert(sourceValue, fromVersion, toVersion);
            if (newVal == null)
            {
                skipped++;
                return null;
            }

            converted++;

            if (newVal.Value >= short.MinValue && newVal.Value <= short.MaxValue)
            {
                return prefix + "PushS " + newVal.Value.ToString();
            }

            return prefix + "Push " + SCO.getPushDisplay(unchecked((uint)newVal.Value));
        }
    }
}