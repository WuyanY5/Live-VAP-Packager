using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("Live VAP Packager V2.2")]
[assembly: System.Reflection.AssemblyProduct("Live VAP Packager")]
[assembly: System.Reflection.AssemblyVersion("2.2.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("2.2.5.0")]

internal static class BatchPackager
{
    private static readonly string[][] Extensions = {
        new[] { ".mp4", ".webp", ".svga", ".png" }, new[] { ".json" }, new[] { ".png", ".jpg", ".jpeg", ".webp", ".ico" }
    };

    private static bool Matches(string path, int kind)
    {
        return Extensions[kind].Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);
    }

    private static string CheckedPart(string value)
    {
        if (String.IsNullOrWhiteSpace(value) || value != value.Trim() ||
            value.EndsWith(".") ||
            value.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new ArgumentException("类型、档位和名称必填，且不能包含非法文件名字符、首尾空格或末尾句点。");
        return value;
    }

    private static readonly Dictionary<string, string> PinyinWords = LoadPinyin();
    private static readonly int PinyinMaxLength = PinyinWords.Keys.Max(word => word.Length);

    private static Dictionary<string, string> LoadPinyin()
    {
        var words = new Dictionary<string, string>();
        using (var reader = new StreamReader(typeof(BatchPackager).Assembly.GetManifestResourceStream("pinyin-data")))
        {
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                int separator = line.IndexOf('\t');
                if (separator > 0) words[line.Substring(0, separator)] = line.Substring(separator + 1);
            }
        }
        return words;
    }

    private static string NamePinyin(string name)
    {
        var result = new System.Text.StringBuilder();
        for (int index = 0; index < name.Length;)
        {
            int length = Math.Min(PinyinMaxLength, name.Length - index);
            string converted = null;
            for (; length > 0; length--)
                if (PinyinWords.TryGetValue(name.Substring(index, length), out converted)) break;
            if (length > 0)
            {
                result.Append(converted.Replace(" ", ""));
                index += length;
            }
            else
            {
                result.Append(name[index]);
                index++;
            }
        }
        if (result.Length > 0) result[0] = Char.ToUpperInvariant(result[0]);
        return result.ToString();
    }

    private static string PresetCode(string value, string[] choices)
    {
        foreach (string choice in choices)
        {
            int separator = choice.IndexOf('（');
            string code = choice.Substring(0, separator);
            if (value == choice || value == code ||
                value == choice.Substring(separator + 1, choice.Length - separator - 2))
                return code;
        }
        return value;
    }

    private static string OuterType(string value)
    {
        string code = PresetCode(value, TypeChoices);
        string choice = TypeChoices.FirstOrDefault(item => item.StartsWith(code + "（", StringComparison.Ordinal));
        return choice == null ? value : PresetLabel(choice, TypeChoices) + "(" + code + ")";
    }

    private static string PresetLabel(string value, string[] choices)
    {
        foreach (string choice in choices)
        {
            int separator = choice.IndexOf('（');
            if (value == choice || value == choice.Substring(0, separator))
                return choice.Substring(separator + 1, choice.Length - separator - 2);
        }
        return value;
    }

    private static readonly string[] TypeChoices = {
        "GF（礼物）", "SG（静态礼物）", "AF（头像框）", "AP（头像挂件）",
        "HF（主页飘）", "MW（麦位光圈）", "PC（资料卡）", "MD（勋章）",
        "VH（座驾）", "BN（横幅）", "NF（昵称框）", "DF（装饰条框）",
        "RB（房间背景）", "UI（UI基础动效）", "EMO（表情包）"
    };

    private static readonly string[] TierChoices = {
        "NT（无定档）", "L（低档）", "M（中档）", "H（高档）", "LUX（豪华）"
    };

    private const int JsonColumn = 4;

    private static bool MissingJson(string[] row)
    {
        return String.Equals(Path.GetExtension(row[3]), ".mp4", StringComparison.OrdinalIgnoreCase)
            && (String.IsNullOrEmpty(row[JsonColumn]) || !File.Exists(row[JsonColumn]));
    }

    internal static string Export(string destination, List<string[]> rows)
    {
        if (rows.Count == 0) throw new ArgumentException("请至少添加一组素材。");
        string timestamp = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow,
            TimeZoneInfo.FindSystemTimeZoneById("China Standard Time")).ToString("yyyyMMdd-HHmmss");
        var names = new List<string>();
        var fileNames = new List<string>();
        var sources = new List<string[]>();
        var unique = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows)
        {
            string name = String.Join("_", new[] { OuterType(row[0]), PresetLabel(row[1], TierChoices), row[2] }.Select(CheckedPart)) + "_" + timestamp;
            if (Regex.IsMatch(name, @"^(CON|PRN|AUX|NUL|COM[1-9¹²³]|LPT[1-9¹²³])(?:\.|$)", RegexOptions.IgnoreCase))
                throw new ArgumentException("Windows 保留文件名：" + name);
            if (!unique.Add(name)) throw new ArgumentException("有重复的成品名称：" + name);
            string[] selected = row.Skip(3).ToArray();
            for (int kind = 0; kind < 3; kind++)
            {
                string source = selected[kind];
                if (kind + 3 == JsonColumn && String.IsNullOrEmpty(source)) continue;
                if (String.IsNullOrEmpty(source) || !File.Exists(source) || !Matches(source, kind))
                    throw new ArgumentException("请检查这组素材是否齐全：" + name);
            }
            names.Add(name);
            fileNames.Add(String.Join("_", new[] {
                NamePinyin(PresetCode(row[0], TypeChoices)),
                NamePinyin(PresetCode(row[1], TierChoices)),
                NamePinyin(row[2])
            }.Select(CheckedPart)));
            sources.Add(selected.Where(path => !String.IsNullOrEmpty(path)).ToArray());
        }

        foreach (string name in names)
            if (unique.Contains(name + ".zip"))
                throw new ArgumentException("素材文件夹与 ZIP 同名：" + name + ".zip");

        string staging = Path.Combine(destination, ".vap-" + Guid.NewGuid().ToString("N"));
        string result = Path.Combine(destination, "Live VAP " + timestamp);
        Directory.CreateDirectory(staging);
        try
        {
            for (int index = 0; index < rows.Count; index++)
            {
                string name = names[index];
                string folder = Directory.CreateDirectory(Path.Combine(staging, name)).FullName;
                using (var zip = ZipFile.Open(Path.Combine(staging, name + ".zip"), ZipArchiveMode.Create))
                {
                    var selected = sources[index];
                    for (int asset = 0; asset < selected.Length; asset++)
                    {
                        string source = selected[asset];
                        string extension = Path.GetExtension(source).ToLowerInvariant();
                        bool isIcon = asset == selected.Length - 1;
                        string file = isIcon ? fileNames[index] + "_icon.png" : fileNames[index] + extension;
                        string copy = Path.Combine(folder, file);
                        if (isIcon) SaveIconPng(source, copy);
                        else File.Copy(source, copy);
                        zip.CreateEntryFromFile(copy, name + "/" + file, CompressionLevel.Fastest);
                    }
                }
            }
            for (int suffix = 2; ; suffix++)
            {
                string candidate = suffix == 2 ? result : result + " (" + (suffix - 1) + ")";
                try
                {
                    Directory.Move(staging, candidate);
                    return candidate;
                }
                catch (IOException)
                {
                    if (!Directory.Exists(candidate) && !File.Exists(candidate)) throw;
                }
            }
        }
        finally
        {
            if (Directory.Exists(staging)) Directory.Delete(staging, true);
        }
    }

    private static DataGridViewCell FileDropTarget(DataGridView grid, DragEventArgs args)
    {
        if (!grid.Enabled || (args.AllowedEffect & DragDropEffects.Copy) == 0 ||
            args.Data == null || !args.Data.GetDataPresent(DataFormats.FileDrop))
            return null;
        var paths = args.Data.GetData(DataFormats.FileDrop) as string[];
        if (paths == null || paths.Length != 1 || !File.Exists(paths[0])) return null;
        Point point = grid.PointToClient(new Point(args.X, args.Y));
        var hit = grid.HitTest(point.X, point.Y);
        if (hit.RowIndex < 0 || hit.ColumnIndex < 3 || hit.ColumnIndex > 5 ||
            !Matches(paths[0], hit.ColumnIndex - 3)) return null;
        return grid[hit.ColumnIndex, hit.RowIndex];
    }

    private static void SaveIconPng(string source, string destination)
    {
        if (String.Equals(Path.GetExtension(source), ".webp", StringComparison.OrdinalIgnoreCase))
        {
            string ffmpeg = Path.Combine(VapToolStartInfo().WorkingDirectory, "win", "ffmpeg.exe");
            var start = new System.Diagnostics.ProcessStartInfo(ffmpeg,
                "-nostdin -hide_banner -loglevel error -i \"" + source +
                "\" -frames:v 1 \"" + destination + "\"") {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true
            };
            using (var process = System.Diagnostics.Process.Start(start))
            {
                string detail = process.StandardError.ReadToEnd();
                process.WaitForExit();
                if (process.ExitCode != 0 || !File.Exists(destination))
                    throw new IOException("图标转换为 PNG 失败。" + Environment.NewLine + detail);
            }
            return;
        }
        using (var image = Image.FromFile(source))
            image.Save(destination, System.Drawing.Imaging.ImageFormat.Png);
    }

    private static Form CreateWindow()
    {
        var form = new Form {
            Text = "Live VAP Packager V2.2", StartPosition = FormStartPosition.CenterScreen,
            ClientSize = new Size(1080, 490), MinimumSize = new Size(840, 350),
            Font = new Font("Microsoft YaHei UI", 10)
        };
        form.Icon = Icon.ExtractAssociatedIcon(typeof(BatchPackager).Assembly.Location);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 52, Padding = new Padding(9, 7, 0, 0) };
        var status = new Label { Dock = DockStyle.Bottom, Height = 40, Padding = new Padding(12, 8, 12, 0),
            Text = "类型、档位和名称必填。主素材支持 MP4、WebP、SVGA、PNG，JSON 可选。可将文件拖到对应单元格。" };
        var grid = new DataGridView {
            Dock = DockStyle.Fill, AllowDrop = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, RowHeadersVisible = false,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
            ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle {
                Padding = new Padding(7, 6, 7, 6), WrapMode = DataGridViewTriState.False
            },
            SelectionMode = DataGridViewSelectionMode.CellSelect, EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2,
            BackgroundColor = SystemColors.Window, RowTemplate = { Height = 38 }
        };
        var fields = new[] { "类型", "档位", "名称" };
        var examples = new[] { "如：礼物", "如：S", "如：星光_01" };
        var fileKinds = new[] { "主素材", "JSON", "图标" };
        for (int index = 0; index < fields.Length; index++)
        {
            if (index < 2)
            {
                var tier = new DataGridViewComboBoxColumn {
                    HeaderText = fields[index], ToolTipText = "选择预设" + fields[index] + "，或直接输入自定义内容",
                    CellTemplate = new EditableChoiceCell(),
                    SortMode = DataGridViewColumnSortMode.NotSortable, FillWeight = 70, MinimumWidth = 130,
                    DefaultCellStyle = new DataGridViewCellStyle { NullValue = "请选择" + fields[index] }
                };
                tier.Items.AddRange(index == 0 ? TypeChoices : TierChoices);
                tier.Items.Add("自定义…");
                grid.Columns.Add(tier);
                continue;
            }
            grid.Columns.Add(new DataGridViewTextBoxColumn {
                HeaderText = fields[index], ToolTipText = "名称必填，支持下划线，例如 LV10_dfgd", SortMode = DataGridViewColumnSortMode.NotSortable,
                FillWeight = 70, MinimumWidth = 88
            });
        }
        foreach (string label in fileKinds)
            grid.Columns.Add(new DataGridViewButtonColumn {
                HeaderText = label, ToolTipText = label == "主素材" ? "支持 MP4、WebP、SVGA、PNG" : label == "JSON" ? "可选" : "必填",
                SortMode = DataGridViewColumnSortMode.NotSortable, FillWeight = 110,
                MinimumWidth = 95, FlatStyle = FlatStyle.Standard
            });
        int numberColumn = grid.Columns.Add(new DataGridViewTextBoxColumn {
            HeaderText = "序号", ReadOnly = true, SortMode = DataGridViewColumnSortMode.NotSortable,
            AutoSizeMode = DataGridViewAutoSizeColumnMode.None, Width = 58,
            DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleCenter }
        });
        grid.Columns[numberColumn].DisplayIndex = 0;
        int pinyinColumn = grid.Columns.Add(new DataGridViewTextBoxColumn {
            HeaderText = "拼音", ReadOnly = true, SortMode = DataGridViewColumnSortMode.NotSortable,
            FillWeight = 90, MinimumWidth = 140, ToolTipText = "根据名称自动生成，首字母大写"
        });
        grid.Columns[pinyinColumn].DisplayIndex = 4;
        grid.CellValueChanged += (sender, args) => {
            if (args.RowIndex >= 0 && args.ColumnIndex == 2)
                grid[pinyinColumn, args.RowIndex].Value = NamePinyin(Convert.ToString(grid[2, args.RowIndex].Value));
        };

        grid.RowsAdded += (sender, args) => {
            for (int row = args.RowIndex; row < args.RowIndex + args.RowCount; row++)
                grid[fields.Length, row].ToolTipText = "选择 MP4、WebP、SVGA 或 PNG";
            grid.InvalidateColumn(numberColumn);
        };
        grid.RowsRemoved += (sender, args) => grid.InvalidateColumn(numberColumn);

        grid.CellClick += (sender, args) => {
            if (args.RowIndex < 0 || args.ColumnIndex < 0 || args.ColumnIndex >= fields.Length) return;
            grid.BeginEdit(true);
            var picker = grid.EditingControl as ComboBox;
            if (picker != null) picker.SelectAll();
        };
        grid.CellFormatting += (sender, args) => {
            if (args.RowIndex < 0 || args.ColumnIndex < 0) return;
            if (args.ColumnIndex == numberColumn)
            {
                args.Value = (args.RowIndex + 1).ToString();
                args.FormattingApplied = true;
                return;
            }
            if (args.ColumnIndex == pinyinColumn || args.ColumnIndex < 2) return;
            if (args.ColumnIndex < fields.Length)
            {
                if (!String.IsNullOrEmpty(Convert.ToString(args.Value))) return;
                args.Value = examples[args.ColumnIndex];
                args.CellStyle.ForeColor = SystemColors.GrayText;
                args.FormattingApplied = true;
                return;
            }

            string path = Convert.ToString(args.Value);
            args.Value = path.Length == 0
                ? "选择" + fileKinds[args.ColumnIndex - fields.Length] + "…"
                : Path.GetFileName(path);
            args.FormattingApplied = true;
        };
        EventHandler updatePinyin = (sender, args) => {
            if (grid.CurrentCell == null || grid.CurrentCell.ColumnIndex != 2) return;
            grid[pinyinColumn, grid.CurrentCell.RowIndex].Value = NamePinyin(((TextBox)sender).Text);
        };
        grid.EditingControlShowing += (sender, args) => {
            var editor = args.Control as TextBox;
            if (editor != null)
            {
                editor.TextChanged -= updatePinyin;
                if (grid.CurrentCell.ColumnIndex == 2) editor.TextChanged += updatePinyin;
            }
            int column = grid.CurrentCell.ColumnIndex;
            if (editor != null && column < fields.Length && grid.CurrentCell.Value == null &&
                editor.Text == examples[column])
                editor.Clear();
        };
        grid.CellContentClick += (sender, args) => {
            if (args.RowIndex < 0 || args.ColumnIndex < fields.Length || args.ColumnIndex == numberColumn || args.ColumnIndex == pinyinColumn) return;
            int kind = args.ColumnIndex - fields.Length;
            var cell = grid[args.ColumnIndex, args.RowIndex];
            string patterns = String.Join(";", Extensions[kind].Select(extension => "*" + extension));
            using (var dialog = new OpenFileDialog {
                Title = "选择" + fileKinds[kind], Filter = fileKinds[kind] + " 文件|" + patterns
            })
            {
                if (dialog.ShowDialog(form) != DialogResult.OK) return;
                cell.Value = dialog.FileName;
                cell.ToolTipText = dialog.FileName;
            }
        };
        DragEventHandler checkDrop = (sender, args) => {
            var cell = FileDropTarget(grid, args);
            args.Effect = cell == null ? DragDropEffects.None : DragDropEffects.Copy;
        };
        grid.DragEnter += checkDrop;
        grid.DragOver += checkDrop;
        grid.DragDrop += (sender, args) => {
            var cell = FileDropTarget(grid, args);
            if (cell == null || !grid.EndEdit()) return;
            var paths = (string[])args.Data.GetData(DataFormats.FileDrop);
            cell.Value = paths[0];
            cell.ToolTipText = paths[0];
            grid.CurrentCell = cell;
            status.Text = "第 " + (cell.RowIndex + 1) + " 组已选择" +
                fileKinds[cell.ColumnIndex - fields.Length] + "：" + Path.GetFileName(paths[0]);
            args.Effect = DragDropEffects.Copy;
        };
        grid.Rows.Add();

        AddButton(actions, "VAP 转换工具", delegate {
            StartTool(form, "VAP 转换工具", VapToolStartInfo);
        });
        string honeycamSettings = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Live VAP Packager", "Honeycam.path");
        string honeycam = LoadHoneycamPath(honeycamSettings) ?? FindInstalledHoneycam();
        AddButton(actions, "WebP 转换工具", delegate {
            if (honeycam == null || !File.Exists(honeycam))
            {
                using (var dialog = new OpenFileDialog {
                    Title = "选择已安装的 Honeycam.exe", Filter = "Honeycam|Honeycam.exe"
                })
                {
                    if (dialog.ShowDialog(form) != DialogResult.OK) return;
                    honeycam = dialog.FileName;
                    try
                    {
                        SaveHoneycamPath(honeycamSettings, honeycam);
                    }
                    catch (Exception error)
                    {
                        MessageBox.Show(form, "本次可以打开 Honeycam，但路径保存失败。" +
                            Environment.NewLine + error.Message, "路径保存失败",
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                }
            }
            StartTool(form, "Honeycam", () => HoneycamStartInfo(honeycam));
        });
        AddButton(actions, "添加一组", delegate { grid.CurrentCell = grid[0, grid.Rows.Add()]; });
        AddButton(actions, "删除选中组", delegate {
            var indices = grid.SelectedCells.Cast<DataGridViewCell>().Select(cell => cell.RowIndex)
                .Distinct().OrderByDescending(index => index).ToArray();
            foreach (int index in indices) grid.Rows.RemoveAt(index);
            if (grid.Rows.Count == 0) grid.Rows.Add();
        });
        AddButton(actions, "导出文件夹和 ZIP", async delegate {
            if (!grid.EndEdit()) return;
            var groups = grid.Rows.Cast<DataGridViewRow>()
                .Select(row => new {
                    Number = row.Index + 1,
                    Values = row.Cells.Cast<DataGridViewCell>().Where(cell => cell.ColumnIndex < 6)
                        .Select(cell => Convert.ToString(cell.Value)).ToArray()
                })
                .Where(group => group.Values.Any(value => value.Length > 0)).ToList();
            var rows = groups.Select(group => group.Values).ToList();
            var withoutJson = groups.Where(group => MissingJson(group.Values)).ToList();
            if (withoutJson.Count > 0)
            {
                string groupList = String.Join(Environment.NewLine, withoutJson.Select(group => {
                    string name = String.Join("_", group.Values.Take(3).Where(value => !String.IsNullOrWhiteSpace(value)));
                    return "第 " + group.Number + " 组" + (name.Length == 0 ? "" : "（" + name + "）");
                }));
                string message = "以下素材组缺少 JSON 文件：" + Environment.NewLine + groupList
                    + Environment.NewLine + Environment.NewLine + "点「确定」继续，这些组只打包 MP4 和图标。";
                if (MessageBox.Show(form, message, "缺少 JSON 文件", MessageBoxButtons.OKCancel,
                    MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.OK) return;
                foreach (var group in withoutJson) group.Values[JsonColumn] = "";
            }
            using (var dialog = new FolderBrowserDialog { Description = "选择导出位置" })
            {
                if (dialog.ShowDialog(form) != DialogResult.OK) return;
                actions.Enabled = grid.Enabled = false;
                status.Text = "正在复制素材和生成 ZIP…";
                FormClosingEventHandler preventClose = (sender, args) => args.Cancel = true;
                form.FormClosing += preventClose;
                try
                {
                    string result = await System.Threading.Tasks.Task.Run(() => Export(dialog.SelectedPath, rows));
                    status.Text = "已导出 " + rows.Count + " 组素材。";
                    if (MessageBox.Show(form, result, "导出完成", MessageBoxButtons.OK,
                        MessageBoxIcon.Information) == DialogResult.OK)
                    {
                        try
                        {
                            using (System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(result) {
                                UseShellExecute = true
                            })) { }
                        }
                        catch (System.ComponentModel.Win32Exception error)
                        {
                            MessageBox.Show(form, result + Environment.NewLine + error.Message,
                                "无法打开文件夹", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        }
                    }
                }
                catch (Exception error)
                {
                    status.Text = "导出失败。";
                    MessageBox.Show(form, error.Message, "导出失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                finally
                {
                    form.FormClosing -= preventClose;
                    actions.Enabled = grid.Enabled = true;
                }
            }
        });
        form.Controls.Add(grid);
        form.Controls.Add(status);
        form.Controls.Add(actions);
        return form;
    }

    private static void StartTool(Form form, string name, Func<System.Diagnostics.ProcessStartInfo> startInfo)
    {
        try
        {
            using (System.Diagnostics.Process.Start(startInfo())) { }
        }
        catch (Exception error)
        {
            MessageBox.Show(form, error.Message, "无法打开 " + name,
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private static string LoadHoneycamPath(string settingsFile)
    {
        try
        {
            if (!File.Exists(settingsFile)) return null;
            string path = File.ReadAllText(settingsFile).Trim();
            return File.Exists(path) ? path : null;
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
        catch (ArgumentException) { return null; }
        catch (NotSupportedException) { return null; }
    }

    private static void SaveHoneycamPath(string settingsFile, string executable)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(settingsFile));
        string temporary = settingsFile + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, Path.GetFullPath(executable), System.Text.Encoding.UTF8);
            if (File.Exists(settingsFile)) File.Replace(temporary, settingsFile, null);
            else File.Move(temporary, settingsFile);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    private static string FindInstalledHoneycam()
    {
        foreach (string root in new[] { Environment.GetEnvironmentVariable("ProgramW6432"),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86) })
        {
            if (String.IsNullOrEmpty(root)) continue;
            string path = Path.Combine(root, "Honeycam", "Honeycam.exe");
            if (File.Exists(path)) return path;
            path = Path.Combine(root, "Bandisoft", "Honeycam", "Honeycam.exe");
            if (File.Exists(path)) return path;
        }
        return null;
    }

    private static System.Diagnostics.ProcessStartInfo HoneycamStartInfo(string executable)
    {
        return new System.Diagnostics.ProcessStartInfo(executable) {
            WorkingDirectory = Path.GetDirectoryName(executable), UseShellExecute = false
        };
    }

    private static System.Diagnostics.ProcessStartInfo VapToolStartInfo()
    {
        string root = Path.Combine(Path.GetDirectoryName(typeof(BatchPackager).Assembly.Location), "vaptool");
        string folder = Directory.Exists(root) ? FindVapTool(root) : null;
        if (folder == null)
            throw new FileNotFoundException("请将完整的 vaptool_win_v版本号 文件夹放入 " + root);
        string java = Path.Combine(folder, "jre", "bin", "javaw.exe");
        return new System.Diagnostics.ProcessStartInfo(java, "-jar animtool.jar") {
            WorkingDirectory = folder,
            UseShellExecute = false
        };
    }

    private static string FindVapTool(string root)
    {
        const string prefix = "vaptool_win_v";
        string selected = null;
        Version latest = null;
        foreach (string folder in Directory.EnumerateDirectories(root, "vaptool_win_v*"))
        {
            string name = Path.GetFileName(folder);
            Version version;
            if (!name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ||
                !Version.TryParse(name.Substring(prefix.Length), out version) ||
                (latest != null && version.CompareTo(latest) <= 0))
                continue;
            if (File.Exists(Path.Combine(folder, "jre", "bin", "javaw.exe")) &&
                File.Exists(Path.Combine(folder, "animtool.jar")) &&
                File.Exists(Path.Combine(folder, "win", "ffmpeg.exe")) &&
                File.Exists(Path.Combine(folder, "win", "mp4edit.exe")))
            {
                selected = folder;
                latest = version;
            }
        }
        return selected;
    }

    private static void AddButton(FlowLayoutPanel panel, string label, EventHandler handler)
    {
        var button = new Button { Text = label, AutoSize = true, Height = 32 };
        button.Click += handler;
        panel.Controls.Add(button);
    }

    [STAThread]
    private static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(CreateWindow());
    }
}


internal sealed class EditableChoiceCell : DataGridViewComboBoxCell
{
    public override void InitializeEditingControl(int rowIndex, object initialFormattedValue,
        DataGridViewCellStyle dataGridViewCellStyle)
    {
        base.InitializeEditingControl(rowIndex, initialFormattedValue, dataGridViewCellStyle);
        var editor = (DataGridViewComboBoxEditingControl)DataGridView.EditingControl;
        editor.DropDownStyle = ComboBoxStyle.DropDown;
        editor.DropDownWidth = Math.Max(editor.Width, 220);
        editor.SelectionChangeCommitted -= SelectCustomChoice;
        editor.SelectionChangeCommitted += SelectCustomChoice;
    }

    private static void SelectCustomChoice(object sender, EventArgs args)
    {
        var editor = (DataGridViewComboBoxEditingControl)sender;
        if (editor.Text != "自定义…") return;
        editor.BeginInvoke(new MethodInvoker(delegate {
            if (editor.IsDisposed || !editor.Visible || editor.Text != "自定义…") return;
            editor.SelectedIndex = -1;
            editor.Text = "";
            editor.EditingControlValueChanged = true;
            editor.EditingControlDataGridView.NotifyCurrentCellDirty(true);
            editor.Focus();
        }));
    }

    public override object ParseFormattedValue(object formattedValue, DataGridViewCellStyle cellStyle,
        System.ComponentModel.TypeConverter formattedValueTypeConverter,
        System.ComponentModel.TypeConverter valueTypeConverter)
    {
        string text = Convert.ToString(formattedValue);
        if (text == "自定义…" || String.IsNullOrWhiteSpace(text)) return null;
        if (!Items.Contains(text)) Items.Add(text);
        return base.ParseFormattedValue(formattedValue, cellStyle,
            formattedValueTypeConverter, valueTypeConverter);
    }
}
