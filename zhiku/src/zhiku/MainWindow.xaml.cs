using Microsoft.Win32;
using System.Windows.Media;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;

namespace Zhiku;

public class MainWindow : Window
{
    private readonly string _dataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Zhiku");
    private string DataFile => Path.Combine(_dataDir, "library.json");
    private LibraryData _data = new();
    private ResourceItem? _selected;
    private bool _binding;
    private string _mode = "Home";
    private readonly ObservableCollection<ResourceItem> _visible = new();
    private readonly TextBox SearchBox = new();
    private readonly DataGrid ItemsGrid = new();
    private readonly ListBox SavedSearchList = new();
    private readonly TextBlock LibraryPathText = new();
    private readonly TextBlock PageTitle = new();
    private readonly TextBlock PageSubtitle = new();
    private readonly TextBlock ListHeading = new();
    private readonly TextBlock VisibleCountText = new();
    private readonly TextBlock StatusText = new();
    private readonly TextBlock DetailTitle = new();
    private readonly TextBlock DetailPath = new();
    private readonly TextBlock EvidenceText = new();
    private readonly TextBlock DuplicateText = new();
    private readonly TextBox AuthorsBox = new();
    private readonly TextBox TagsBox = new();
    private readonly ComboBox StatusFilter = new();
    private readonly ProgressBar ScanProgress = new();
    private Button AddFolderButton = new();
    private Button ScanButton = new();
    private Button ReviewNav = new();

    public MainWindow()
    {
        Title = "知库 · 本地文献管理";
        Width = 1320; Height = 820; MinWidth = 1020; MinHeight = 680;
        Background = Brush("#F4F7FB");
        FontFamily = new FontFamily("Microsoft YaHei UI");
        Content = BuildLayout();
        ItemsGrid.ItemsSource = _visible;
        LoadData();
        RefreshAll();
        SearchBox.Focus();
    }

    private static SolidColorBrush Brush(string color) => new((Color)ColorConverter.ConvertFromString(color));
    private static TextBlock Label(string text, double size = 13, bool bold = false, string color = "#17243A") =>
        new() { Text = text, FontSize = size, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, Foreground = Brush(color), TextWrapping = TextWrapping.Wrap };
    private static TextBlock WithMargin(TextBlock text, Thickness margin) { text.Margin = margin; return text; }
    private Button MakeButton(string text, RoutedEventHandler click, string bg = "#FFFFFF", string fg = "#17243A")
    {
        var b = new Button { Content = text, Margin = new Thickness(3), Padding = new Thickness(13, 9, 13, 9), Background = Brush(bg), Foreground = Brush(fg), BorderBrush = Brush("#D9E2EF"), BorderThickness = new Thickness(1), Cursor = System.Windows.Input.Cursors.Hand };
        b.Click += click; return b;
    }
    private static void Place(Panel parent, UIElement child, int row, int col = 0)
    {
        Grid.SetRow(child, row); Grid.SetColumn(child, col); parent.Children.Add(child);
    }
    private UIElement BuildLayout()
    {
        var root = new Grid();
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var side = new DockPanel { Background = Brush("#14243B"), LastChildFill = true };
        side.Margin = new Thickness(0);
        var brand = new StackPanel { Margin = new Thickness(22, 25, 16, 20) };
        brand.Children.Add(Label("知库", 27, true, "#FFFFFF"));
        brand.Children.Add(Label("你的本地资料空间", 12, false, "#AAB8CD"));
        DockPanel.SetDock(brand, Dock.Top); side.Children.Add(brand);
        var sideBottom = new StackPanel { Margin = new Thickness(14), VerticalAlignment = VerticalAlignment.Bottom };
        sideBottom.Children.Add(new Border { Height = 1, Background = Brush("#35465C"), Margin = new Thickness(0, 8, 0, 10) });
        sideBottom.Children.Add(MakeButton("⚙   设置与数据", Settings_Click, "#14243B", "#D4DCE8"));
        sideBottom.Children.Add(LibraryPathText);
        LibraryPathText.Foreground = Brush("#8FA0B7"); LibraryPathText.FontSize = 10; LibraryPathText.Margin = new Thickness(10, 6, 4, 0);
        DockPanel.SetDock(sideBottom, Dock.Bottom); side.Children.Add(sideBottom);
        var nav = new StackPanel { Margin = new Thickness(14, 0, 14, 0) };
        nav.Children.Add(MakeButton("⌂   首页", Home_Click, "#223954", "#FFFFFF"));
        nav.Children.Add(MakeButton("▤   全部资料", Library_Click, "#14243B", "#D4DCE8"));
        ReviewNav = MakeButton("✦   待确认建议", Review_Click, "#14243B", "#D4DCE8");
        nav.Children.Add(ReviewNav);
        nav.Children.Add(Label("我的集合", 11, false, "#8FA0B7"));
        SavedSearchList.Background = Brush("#14243B"); SavedSearchList.Foreground = Brush("#D4DCE8"); SavedSearchList.BorderThickness = new Thickness(0); SavedSearchList.SelectionChanged += SavedSearch_SelectionChanged; SavedSearchList.DisplayMemberPath = "Name"; SavedSearchList.MaxHeight = 190;
        nav.Children.Add(SavedSearchList); DockPanel.SetDock(nav, Dock.Top); side.Children.Add(nav);
        Place(root, side, 0, 0);

        var main = new Grid { Margin = new Thickness(28, 22, 28, 20) };
        main.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        main.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        main.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        main.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var header = new Grid { Margin = new Thickness(0, 0, 0, 15) };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var titles = new StackPanel(); PageTitle.FontSize = 25; PageTitle.FontWeight = FontWeights.Bold; PageTitle.Foreground = Brush("#17243A"); PageSubtitle.Foreground = Brush("#67758B"); PageSubtitle.Margin = new Thickness(0, 5, 0, 0);
        titles.Children.Add(PageTitle); titles.Children.Add(PageSubtitle); Place(header, titles, 0);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        AddFolderButton = MakeButton("＋ 添加资料文件夹", AddFolder_Click, "#2563EB", "#FFFFFF"); AddFolderButton.FontWeight = FontWeights.SemiBold;
        ScanButton = MakeButton("重新扫描", Scan_Click);
        actions.Children.Add(AddFolderButton); actions.Children.Add(ScanButton); Place(header, actions, 0, 1); Place(main, header, 0);

        var search = new Grid { Margin = new Thickness(0, 0, 0, 15) };
        search.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); search.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        SearchBox.Height = 42; SearchBox.FontSize = 14; SearchBox.VerticalContentAlignment = VerticalAlignment.Center; SearchBox.TextChanged += SearchBox_TextChanged;
        Place(search, SearchBox, 0);
        var hint = Label("⌕  搜索标题、作者、标签或正文", 13, false, "#8A97A8"); hint.Margin = new Thickness(12, 0, 0, 0); hint.VerticalAlignment = VerticalAlignment.Center; hint.IsHitTestVisible = false;
        // Keep hint visual until the first keystroke; search remains fully keyboard accessible.
        Place(search, hint, 0);
        SearchBox.GotKeyboardFocus += (_, _) => hint.Visibility = Visibility.Collapsed;
        SearchBox.LostKeyboardFocus += (_, _) => hint.Visibility = SearchBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        var searchActions = new StackPanel { Orientation = Orientation.Horizontal };
        StatusFilter.Items.Add("全部状态"); StatusFilter.Items.Add("未读"); StatusFilter.Items.Add("在读"); StatusFilter.Items.Add("已读");
        StatusFilter.SelectedIndex = 0; StatusFilter.MinWidth = 100; StatusFilter.Margin = new Thickness(8, 3, 4, 3); StatusFilter.SelectionChanged += (_, _) => FilterItems();
        searchActions.Children.Add(StatusFilter); searchActions.Children.Add(MakeButton("保存搜索", SaveSearch_Click));
        Place(search, searchActions, 0, 1);
        Place(main, search, 1);

        var content = new Grid(); content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(330) });
        var listBorder = new Border { Background = Brushes.White, BorderBrush = Brush("#E1E7F0"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Margin = new Thickness(0, 0, 16, 0) };
        var listDock = new DockPanel();
        var listHeader = new DockPanel { Background = Brush("#F8FAFD"), Margin = new Thickness(0), LastChildFill = true };
        ListHeading.FontSize = 14; ListHeading.FontWeight = FontWeights.SemiBold; ListHeading.Margin = new Thickness(15, 12, 0, 12);
        VisibleCountText.FontSize = 12; VisibleCountText.Foreground = Brush("#67758B"); VisibleCountText.Margin = new Thickness(0, 12, 15, 12);
        DockPanel.SetDock(VisibleCountText, Dock.Right); listHeader.Children.Add(VisibleCountText); listHeader.Children.Add(ListHeading);
        DockPanel.SetDock(listHeader, Dock.Top); listDock.Children.Add(listHeader);
        ItemsGrid.AutoGenerateColumns = false; ItemsGrid.IsReadOnly = true; ItemsGrid.CanUserAddRows = false; ItemsGrid.HeadersVisibility = DataGridHeadersVisibility.Column; ItemsGrid.GridLinesVisibility = DataGridGridLinesVisibility.Horizontal; ItemsGrid.BorderThickness = new Thickness(0); ItemsGrid.RowHeight = 54; ItemsGrid.SelectionMode = DataGridSelectionMode.Extended; ItemsGrid.SelectionChanged += ItemsGrid_SelectionChanged; ItemsGrid.MouseDoubleClick += ItemsGrid_DoubleClick; ItemsGrid.Background = Brushes.White;
        ItemsGrid.Columns.Add(new DataGridTextColumn { Header = "资料标题", Binding = new System.Windows.Data.Binding("Title"), Width = new DataGridLength(2.2, DataGridLengthUnitType.Star) });
        ItemsGrid.Columns.Add(new DataGridTextColumn { Header = "作者", Binding = new System.Windows.Data.Binding("AuthorsDisplay"), Width = new DataGridLength(1.1, DataGridLengthUnitType.Star) });
        ItemsGrid.Columns.Add(new DataGridTextColumn { Header = "年份", Binding = new System.Windows.Data.Binding("Year"), Width = 60 });
        ItemsGrid.Columns.Add(new DataGridTextColumn { Header = "主题标签", Binding = new System.Windows.Data.Binding("TagsDisplay"), Width = new DataGridLength(1.5, DataGridLengthUnitType.Star) });
        ItemsGrid.Columns.Add(new DataGridTextColumn { Header = "文件", Binding = new System.Windows.Data.Binding("AttachmentDisplay"), Width = 75 });
        listDock.Children.Add(ItemsGrid); listBorder.Child = listDock; Place(content, listBorder, 0);

        var detail = new Border { Background = Brushes.White, BorderBrush = Brush("#E1E7F0"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(18) };
        var detailStack = new StackPanel();
        detailStack.Children.Add(Label("资料详情", 14, true));
        DetailTitle.FontSize = 19; DetailTitle.FontWeight = FontWeights.Bold; DetailTitle.Margin = new Thickness(0, 18, 0, 6); detailStack.Children.Add(DetailTitle);
        DetailPath.FontSize = 11; DetailPath.Foreground = Brush("#67758B"); detailStack.Children.Add(DetailPath);
        detailStack.Children.Add(WithMargin(Label("作者 / 编者 / 译者", 12, true), new Thickness(0, 18, 0, 6)));
        AuthorsBox.ToolTip = "以分号分隔姓名"; AuthorsBox.TextChanged += Metadata_Changed; detailStack.Children.Add(AuthorsBox);
        detailStack.Children.Add(WithMargin(Label("主题标签", 12, true), new Thickness(0, 14, 0, 6)));
        TagsBox.ToolTip = "以逗号分隔标签"; TagsBox.TextChanged += Metadata_Changed; detailStack.Children.Add(TagsBox);
        detailStack.Children.Add(WithMargin(Label("主题建议依据", 12, true), new Thickness(0, 14, 0, 6)));
        EvidenceText.Foreground = Brush("#67758B"); EvidenceText.FontSize = 12; detailStack.Children.Add(EvidenceText);
        var buttons = new WrapPanel { Margin = new Thickness(0, 12, 0, 4) };
        buttons.Children.Add(MakeButton("接受建议", AcceptSuggestion_Click, "#E8F2FF", "#1558C0")); buttons.Children.Add(MakeButton("打开文件", Open_Click)); buttons.Children.Add(MakeButton("阅读状态", Status_Click));
        detailStack.Children.Add(buttons); DuplicateText.Foreground = Brush("#A45B00"); DuplicateText.FontSize = 11; detailStack.Children.Add(DuplicateText);
        detailStack.Children.Add(MakeButton("将选中项合并为同一资料", Merge_Click));
        detail.Child = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = detailStack }; Place(content, detail, 0, 1); Place(main, content, 2);
        var footer = new Grid { Margin = new Thickness(0, 12, 0, 0) };
        StatusText.Foreground = Brush("#67758B"); StatusText.FontSize = 11; Place(footer, StatusText, 0);
        ScanProgress.Width = 160; ScanProgress.Height = 8; ScanProgress.IsIndeterminate = true; ScanProgress.Visibility = Visibility.Collapsed; Place(footer, ScanProgress, 0, 1); Place(main, footer, 3);
        Place(root, main, 0, 1);
        return root;
    }

    private void LoadData()
    {
        try
        {
            Directory.CreateDirectory(_dataDir);
            if (File.Exists(DataFile)) _data = JsonSerializer.Deserialize<LibraryData>(File.ReadAllText(DataFile)) ?? new();
        }
        catch (Exception ex) { MessageBox.Show($"读取本地资料库失败，将建立新资料库。\n{ex.Message}", "知库", MessageBoxButton.OK, MessageBoxImage.Warning); _data = new(); }
    }

    private void SaveData()
    {
        Directory.CreateDirectory(_dataDir);
        var temp = DataFile + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(_data, new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
        File.Move(temp, DataFile, true);
    }

    private void RefreshAll()
    {
        SavedSearchList.ItemsSource = null;
        SavedSearchList.ItemsSource = _data.SavedSearches;
        FilterItems();
        if (_selected != null) ShowDetail(_selected);
        LibraryPathText.Text = $"{_data.Folders.Count} 个资料文件夹 · 本地索引";
        if (_mode == "Home")
        {
            PageTitle.Text = "欢迎回来";
            PageSubtitle.Text = $"已整理 {_data.Items.Count} 条 · 待确认 {_data.Items.Sum(x => x.Suggestions.Count)} 项 · 正在处理 0 个文件";
            ListHeading.Text = "最近添加";
        }
        ReviewNav.Content = $"✦   待确认建议 ({_data.Items.Sum(x => x.Suggestions.Count)})";
    }

    private void FilterItems()
    {
        var q = SearchBox.Text?.Trim() ?? "";
        IEnumerable<ResourceItem> results = _data.Items;
        if (_mode == "Review") results = results.Where(x => x.Suggestions.Count > 0);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var terms = q.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            results = results.Where(item => terms.All(term =>
                item.SearchText.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                item.Title.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                item.AuthorsDisplay.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                item.TagsDisplay.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                item.Attachments.Any(a => Path.GetFileName(a.Path).Contains(term, StringComparison.OrdinalIgnoreCase))));
        }
        if (StatusFilter.SelectedItem is string status && status != "全部状态") results = results.Where(item => item.ReadingStatus == status);
        var list = results.OrderByDescending(x => x.AddedAt).ToList();
        _visible.Clear();
        foreach (var item in list) _visible.Add(item);
        VisibleCountText.Text = $"{list.Count} 条";
        if (_mode == "Review") ListHeading.Text = "等待你确认的建议";
        else if (!string.IsNullOrWhiteSpace(q)) ListHeading.Text = "搜索结果";
        else if (_mode == "Library") ListHeading.Text = "全部资料";
        else if (_mode == "Home") ListHeading.Text = "最近添加";
    }

    private void AddFolder_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "选择论文或电子书所在文件夹", Multiselect = false };
        if (dialog.ShowDialog() != true) return;
        var folder = Path.GetFullPath(dialog.FolderName);
        if (!_data.Folders.Contains(folder, StringComparer.OrdinalIgnoreCase)) _data.Folders.Add(folder);
        SaveData();
        _ = ScanFoldersAsync(new[] { folder });
    }

    private async void Scan_Click(object sender, RoutedEventArgs e) => await ScanFoldersAsync(_data.Folders);

    private async Task ScanFoldersAsync(IEnumerable<string> folders)
    {
        var roots = folders.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (roots.Count == 0) { MessageBox.Show("先添加一个本地资料文件夹。", "知库"); return; }
        ScanProgress.Visibility = Visibility.Visible;
        StatusText.Text = "正在扫描文件；已完成的资料会逐条出现在列表中……";
        SetBusy(true);
        int added = 0, relocated = 0, failed = 0;
        var known = _data.Items.SelectMany(i => i.Attachments.Select(a => (Item: i, Attachment: a))).ToList();
        foreach (var root in roots)
        {
            IEnumerable<string> files;
            try { files = Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories).Where(IsSupported).ToList(); }
            catch { failed++; continue; }
            foreach (var path in files)
            {
                try
                {
                    var full = Path.GetFullPath(path);
                    if (known.Any(x => x.Attachment.Path.Equals(full, StringComparison.OrdinalIgnoreCase))) continue;
                    var hash = await Task.Run(() => HashFile(full));
                    var hashMatch = known.FirstOrDefault(x => x.Attachment.Hash == hash);
                    if (hashMatch.Attachment != null)
                    {
                        if (File.Exists(hashMatch.Attachment.Path))
                        {
                            hashMatch.Item.Attachments.Add(new Attachment { Path = full, Hash = hash, Format = Path.GetExtension(full).TrimStart('.').ToUpperInvariant(), LastSeen = DateTime.Now });
                            known.Add((hashMatch.Item, hashMatch.Item.Attachments[^1]));
                        }
                        else
                        {
                            hashMatch.Attachment.Path = full;
                            hashMatch.Attachment.LastSeen = DateTime.Now;
                        }
                        relocated++;
                        continue;
                    }
                    var extracted = await Task.Run(() => Extract(full));
                    var title = !string.IsNullOrWhiteSpace(extracted.Title) ? extracted.Title! : CleanTitle(Path.GetFileNameWithoutExtension(full));
                    var item = new ResourceItem
                    {
                        Id = Guid.NewGuid().ToString("N"), Title = title, Year = extracted.Year ?? GuessYear(title),
                        AddedAt = DateTime.Now, SearchTextValue = extracted.Text.Length > 150_000 ? extracted.Text[..150_000] : extracted.Text, Attachments = new(),
                        ReadingStatus = "未读"
                    };
                    item.Attachments.Add(new Attachment { Path = full, Hash = hash, Format = Path.GetExtension(full).TrimStart('.').ToUpperInvariant(), LastSeen = DateTime.Now });
                    if (!string.IsNullOrWhiteSpace(extracted.Author)) item.People.Add(new PersonRole { Name = extracted.Author!, Role = "作者" });
                    item.Suggestions.AddRange(SuggestTags(item.Title, item.SearchText));
                    var dupes = _data.Items.Select(x => (Item: x, Evidence: DuplicateEvidence(x, item)))
                        .Where(x => x.Evidence != null).OrderByDescending(x => x.Evidence!.Length).Take(3).ToList();
                    if (dupes.Count > 0)
                    {
                        foreach (var duplicate in dupes)
                            item.Suggestions.Add(new Suggestion { Value = $"可能与《{duplicate.Item.Title}》重复", Evidence = duplicate.Evidence! + "；请检查版本后手动合并或忽略。", Kind = "duplicate" });
                    }
                    _data.Items.Add(item);
                    known.Add((item, item.Attachments[0]));
                    added++;
                    if ((added + relocated) % 8 == 0) { SaveData(); RefreshAll(); await Task.Yield(); }
                }
                catch { failed++; }
            }
        }
        SaveData();
        ScanProgress.Visibility = Visibility.Collapsed;
        SetBusy(false);
        StatusText.Text = $"扫描完成：新增 {added} 条，找回 {relocated} 个文件，跳过或无法读取 {failed} 个。";
        RefreshAll();
    }

    private static bool IsSupported(string file)
    {
        var ext = Path.GetExtension(file).ToLowerInvariant();
        return ext is ".pdf" or ".epub" or ".txt" or ".md" or ".markdown";
    }

    private static string HashFile(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    private static Extracted Extract(string path)
    {
        var ext = Path.GetExtension(path).ToLowerInvariant();
        try
        {
            if (ext is ".txt" or ".md" or ".markdown") return new Extracted { Text = File.ReadAllText(path), Title = null };
            if (ext == ".epub")
            {
                using var zip = ZipFile.OpenRead(path);
                var opf = zip.Entries.FirstOrDefault(x => x.FullName.EndsWith(".opf", StringComparison.OrdinalIgnoreCase));
                string? title = null, author = null;
                if (opf != null)
                {
                    using var reader = new StreamReader(opf.Open());
                    var xml = reader.ReadToEnd();
                    title = Regex.Match(xml, @"<dc:title[^>]*>(.*?)</dc:title>", RegexOptions.IgnoreCase | RegexOptions.Singleline).Groups[1].Value;
                    author = Regex.Match(xml, @"<dc:creator[^>]*>(.*?)</dc:creator>", RegexOptions.IgnoreCase | RegexOptions.Singleline).Groups[1].Value;
                    title = System.Net.WebUtility.HtmlDecode(Regex.Replace(title, "<.*?>", " ")).Trim();
                    author = System.Net.WebUtility.HtmlDecode(Regex.Replace(author, "<.*?>", " ")).Trim();
                }
                var text = new StringBuilder();
                foreach (var entry in zip.Entries.Where(x => x.FullName.EndsWith(".xhtml", StringComparison.OrdinalIgnoreCase) || x.FullName.EndsWith(".html", StringComparison.OrdinalIgnoreCase)).Take(80))
                {
                    using var reader = new StreamReader(entry.Open());
                    text.Append(' ').Append(Regex.Replace(System.Net.WebUtility.HtmlDecode(reader.ReadToEnd()), "<[^>]+>", " "));
                }
                return new Extracted { Title = string.IsNullOrWhiteSpace(title) ? null : title, Author = string.IsNullOrWhiteSpace(author) ? null : author, Text = text.ToString() };
            }
            if (ext == ".pdf")
            {
                var bytes = File.ReadAllBytes(path);
                var raw = Encoding.Latin1.GetString(bytes);
                var titleMatch = Regex.Match(raw, @"/Title\s*\(((?:\\.|[^\\)])*)\)");
                var authorMatch = Regex.Match(raw, @"/Author\s*\(((?:\\.|[^\\)])*)\)");
                var title = titleMatch.Success ? UnescapePdfLiteral(titleMatch.Groups[1].Value) : null;
                var author = authorMatch.Success ? UnescapePdfLiteral(authorMatch.Groups[1].Value) : null;
                var streams = new List<string>();
                var cmapBlocks = new List<string>();
                foreach (Match match in Regex.Matches(raw, @"(?s)(<<.*?>>)\s*stream\r?\n(.*?)\r?\nendstream"))
                {
                    var streamBytes = Encoding.Latin1.GetBytes(match.Groups[2].Value);
                    string content = match.Groups[2].Value;
                    if (match.Groups[1].Value.Contains("/FlateDecode", StringComparison.Ordinal))
                    {
                        try { using var input = new MemoryStream(streamBytes); using var inflate = new ZLibStream(input, CompressionMode.Decompress); using var output = new MemoryStream(); inflate.CopyTo(output); content = Encoding.Latin1.GetString(output.ToArray()); }
                        catch { try { using var input = new MemoryStream(streamBytes, 2, Math.Max(0, streamBytes.Length - 6)); using var inflate = new DeflateStream(input, CompressionMode.Decompress); using var output = new MemoryStream(); inflate.CopyTo(output); content = Encoding.Latin1.GetString(output.ToArray()); } catch { continue; } }
                    }
                    streams.Add(content);
                    if (content.Contains("beginbfchar") || content.Contains("beginbfrange")) cmapBlocks.Add(content);
                }
                var cmap = ParseCMap(cmapBlocks);
                var extractedText = string.Join(" ", streams.SelectMany(s => ExtractTextOperators(s, cmap)).Where(s => !string.IsNullOrWhiteSpace(s)));
                return new Extracted { Text = extractedText, Title = string.IsNullOrWhiteSpace(title) ? null : title, Author = string.IsNullOrWhiteSpace(author) ? null : author };
            }
        }
        catch { }
        return new Extracted { Text = "" };
    }

    private static string UnescapePdfLiteral(string value) =>
        Regex.Replace(value, @"\\([nrtbf()\\])|\\([0-7]{1,3})", m =>
        {
            if (m.Groups[1].Success) return m.Groups[1].Value switch { "n" => "\n", "r" => "\r", "t" => "\t", "b" => "\b", "f" => "\f", var x => x };
            try { return ((char)Convert.ToInt32(m.Groups[2].Value, 8)).ToString(); } catch { return ""; }
        });

    private static Dictionary<string, string> ParseCMap(IEnumerable<string> blocks)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var block in blocks)
        {
            foreach (Match section in Regex.Matches(block, @"(?s)beginbfchar(.*?)endbfchar"))
                foreach (Match pair in Regex.Matches(section.Groups[1].Value, @"<([0-9A-Fa-f]+)>\s*<([0-9A-Fa-f]+)>"))
                    try { map[pair.Groups[1].Value] = Encoding.BigEndianUnicode.GetString(Convert.FromHexString(pair.Groups[2].Value)); } catch { }
            foreach (Match section in Regex.Matches(block, @"(?s)beginbfrange(.*?)endbfrange"))
                foreach (Match range in Regex.Matches(section.Groups[1].Value, @"<([0-9A-Fa-f]+)>\s*<([0-9A-Fa-f]+)>\s*<([0-9A-Fa-f]+)>"))
                {
                    try
                    {
                        var start = Convert.ToInt32(range.Groups[1].Value, 16); var end = Convert.ToInt32(range.Groups[2].Value, 16); var dest = Convert.ToInt32(range.Groups[3].Value, 16);
                        var width = range.Groups[1].Value.Length;
                        for (int n = start; n <= end && n - start < 4096; n++) map[n.ToString($"X{width}")]=char.ConvertFromUtf32(dest + n - start);
                    } catch { }
                }
        }
        return map;
    }

    private static IEnumerable<string> ExtractTextOperators(string stream, Dictionary<string, string> cmap)
    {
        foreach (Match match in Regex.Matches(stream, @"\(((?:\\.|[^\\)])*)\)\s*Tj|\[((?:.|\r|\n)*?)\]\s*TJ|<([0-9A-Fa-f]+)>\s*Tj"))
        {
            if (match.Groups[1].Success) yield return DecodePdfLiteral(match.Groups[1].Value, cmap);
            else if (match.Groups[2].Success)
            {
                foreach (Match part in Regex.Matches(match.Groups[2].Value, @"\(((?:\\.|[^\\)])*)\)|<([0-9A-Fa-f]+)>"))
                    yield return part.Groups[1].Success ? DecodePdfLiteral(part.Groups[1].Value, cmap) : DecodePdfHex(part.Groups[2].Value, cmap);
            }
            else if (match.Groups[3].Success) yield return DecodePdfHex(match.Groups[3].Value, cmap);
        }
    }
    private static string DecodePdfLiteral(string value, Dictionary<string, string> cmap)
    {
        var unescaped = UnescapePdfLiteral(value);
        var mapped = new StringBuilder();
        foreach (var c in Encoding.Latin1.GetBytes(unescaped))
            mapped.Append(cmap.TryGetValue(((int)c).ToString("X2"), out var hit) ? hit : ((char)c).ToString());
        return mapped.ToString();
    }
    private static string DecodePdfHex(string value, Dictionary<string, string> cmap)
    {
        if (value.Length % 2 != 0) value += "0";
        if (cmap.Count == 0)
        {
            try { return Encoding.BigEndianUnicode.GetString(Convert.FromHexString(value)); } catch { return ""; }
        }
        var result = new StringBuilder();
        var widths = cmap.Keys.Select(k => k.Length).Distinct().OrderByDescending(x => x).ToList();
        int i = 0;
        while (i < value.Length)
        {
            var width = widths.FirstOrDefault(w => i + w <= value.Length && cmap.ContainsKey(value.Substring(i, w)));
            if (width > 0) { result.Append(cmap[value.Substring(i, width)]); i += width; }
            else { result.Append('?'); i += Math.Min(widths.LastOrDefault(2), value.Length - i); }
        }
        return result.ToString();
    }

    private static List<Suggestion> SuggestTags(string title, string text)
    {
        var sample = (title + " " + text).ToLowerInvariant();
        var rules = new (string Tag, string[] Words)[]
        {
            ("人工智能", new[] {"artificial intelligence", "machine learning", "deep learning", "neural network", "large language model", "人工智能", "机器学习", "深度学习"}),
            ("气候与环境", new[] {"climate", "carbon", "sustainability", "environment", "气候", "碳排放", "环境"}),
            ("教育", new[] {"education", "learning outcome", "pedagogy", "curriculum", "教育", "教学", "课程"}),
            ("经济学", new[] {"economics", "market", "inflation", "economic", "经济", "市场", "通胀"}),
            ("心理学", new[] {"psychology", "cognition", "behavior", "mental health", "心理", "认知", "行为"}),
            ("生物与医学", new[] {"biology", "clinical", "patient", "genome", "medical", "生物", "临床", "基因"}),
            ("物理", new[] {"physics", "quantum", "particle", "物理", "量子"}),
            ("历史", new[] {"history", "historical", "archive", "历史", "档案"}),
            ("文学", new[] {"literature", "novel", "poetry", "literary", "文学", "小说", "诗歌"})
        };
        var suggestions = new List<Suggestion>();
        foreach (var (tag, words) in rules)
        {
            var hits = words.Where(w => sample.Contains(w, StringComparison.OrdinalIgnoreCase)).Take(4).ToList();
            if (hits.Count > 0)
                suggestions.Add(new Suggestion { Value = tag, Evidence = "标题或正文命中：" + string.Join("、", hits), Kind = "tag" });
        }
        return suggestions;
    }

    private static string CleanTitle(string text) => Regex.Replace(text.Replace('_', ' ').Replace('-', ' '), @"\s+", " ").Trim();
    private static string SameTitleKey(string text) => Regex.Replace(text.ToLowerInvariant(), @"[\W_]+", "");
    private static string? DuplicateEvidence(ResourceItem oldItem, ResourceItem newItem)
    {
        var oldTitle = SameTitleKey(oldItem.Title);
        var newTitle = SameTitleKey(newItem.Title);
        if (oldTitle.Length < 8 || newTitle.Length < 8) return null;
        bool exactTitle = oldTitle == newTitle;
        bool closeTitle = exactTitle || oldTitle.Contains(newTitle, StringComparison.Ordinal) || newTitle.Contains(oldTitle, StringComparison.Ordinal);
        var oldAuthors = oldItem.People.Select(p => SameTitleKey(p.Name)).Where(n => n.Length > 2).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var newAuthors = newItem.People.Select(p => SameTitleKey(p.Name)).Where(n => n.Length > 2).ToHashSet(StringComparer.OrdinalIgnoreCase);
        bool authorMatch = oldAuthors.Count > 0 && newAuthors.Count > 0 && oldAuthors.Overlaps(newAuthors);
        bool yearMatch = oldItem.Year.HasValue && newItem.Year.HasValue && oldItem.Year == newItem.Year;
        if (!exactTitle && !(closeTitle && (authorMatch || yearMatch))) return null;
        var evidence = new List<string> { exactTitle ? "标题一致" : "标题相似" };
        if (authorMatch) evidence.Add("作者匹配");
        if (yearMatch) evidence.Add($"年份均为 {newItem.Year}");
        return string.Join("，", evidence);
    }
    private static int? GuessYear(string text)
    {
        var m = Regex.Match(text, @"(?<!\d)(19|20)\d{2}(?!\d)");
        return m.Success ? int.Parse(m.Value) : null;
    }

    private void SetBusy(bool busy)
    {
        AddFolderButton.IsEnabled = !busy;
        ScanButton.IsEnabled = !busy;
    }

    private void ItemsGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _selected = ItemsGrid.SelectedItem as ResourceItem;
        if (_selected != null) ShowDetail(_selected);
    }

    private void ShowDetail(ResourceItem item)
    {
        _binding = true;
        DetailTitle.Text = item.Title;
        DetailPath.Text = item.Attachments.Count == 0 ? "没有关联文件" : $"{item.Attachments.Count} 个文件 · {item.Attachments[0].Path}";
        AuthorsBox.Text = string.Join("; ", item.People.Select(x => $"{x.Name}（{x.Role}）"));
        TagsBox.Text = string.Join(", ", item.Tags);
        var tagSuggestions = item.Suggestions.Where(x => x.Kind == "tag").ToList();
        EvidenceText.Text = tagSuggestions.Count == 0 ? "目前没有主题标签建议。可手动编辑标签；PDF 正文索引需要后续 OCR/解析能力。" :
            string.Join("\n", tagSuggestions.Select(x => $"• {x.Value}：{x.Evidence}"));
        DuplicateText.Text = string.Join("\n", item.Suggestions.Where(x => x.Kind == "duplicate").Select(x => x.Value + "。" + x.Evidence));
        _binding = false;
    }

    private void Metadata_Changed(object sender, TextChangedEventArgs e)
    {
        if (_binding || _selected == null) return;
        _selected.Tags = TagsBox.Text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        _selected.People = AuthorsBox.Text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(x => ParsePerson(x)).ToList();
        SaveData();
        var index = ItemsGrid.SelectedIndex;
        FilterItems();
        ItemsGrid.SelectedIndex = index;
    }

    private static PersonRole ParsePerson(string value)
    {
        var m = Regex.Match(value, @"^(.*?)（(作者|编者|译者)）$");
        return m.Success ? new PersonRole { Name = m.Groups[1].Value.Trim(), Role = m.Groups[2].Value } : new PersonRole { Name = value.Trim(), Role = "作者" };
    }

    private void AcceptSuggestion_Click(object sender, RoutedEventArgs e)
    {
        if (_selected == null) return;
        foreach (var suggestion in _selected.Suggestions.Where(x => x.Kind == "tag").ToList())
            if (!_selected.Tags.Contains(suggestion.Value, StringComparer.OrdinalIgnoreCase)) _selected.Tags.Add(suggestion.Value);
        _selected.Suggestions.RemoveAll(x => x.Kind == "tag");
        SaveData(); RefreshAll();
    }

    private void Open_Click(object sender, RoutedEventArgs e) => OpenSelected();
    private void ItemsGrid_DoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e) => OpenSelected();
    private void OpenSelected()
    {
        if (_selected == null) return;
        var attachment = _selected.Attachments.FirstOrDefault();
        if (attachment == null) return;
        if (_selected.Attachments.Count > 1)
        {
            var menu = new ContextMenu();
            foreach (var item in _selected.Attachments)
            {
                var entry = new MenuItem { Header = $"{item.Format} · {Path.GetFileName(item.Path)}", Tag = item.Path };
                entry.Click += (_, _) => OpenPath((string)entry.Tag);
                menu.Items.Add(entry);
            }
            menu.IsOpen = true;
            return;
        }
        OpenPath(attachment.Path);
    }
    private void OpenPath(string file)
    {
        if (!File.Exists(file)) { MessageBox.Show("找不到文件。请重新扫描原目录，或使用“重新定位”功能。", "知库"); return; }
        try { Process.Start(new ProcessStartInfo(file) { UseShellExecute = true }); } catch (Exception ex) { MessageBox.Show(ex.Message, "无法打开文件"); }
    }

    private void Status_Click(object sender, RoutedEventArgs e)
    {
        if (_selected == null) return;
        var states = new[] { "未读", "在读", "已读" };
        _selected.ReadingStatus = states[(Array.IndexOf(states, _selected.ReadingStatus) + 1) % states.Length];
        StatusText.Text = $"《{_selected.Title}》已标记为：{_selected.ReadingStatus}";
        SaveData();
    }

    private void Merge_Click(object sender, RoutedEventArgs e)
    {
        var selected = ItemsGrid.SelectedItems.Cast<ResourceItem>().Distinct().ToList();
        if (selected.Count < 2) { MessageBox.Show("在列表中按住 Ctrl 选择至少两条资料后再合并。", "合并资料"); return; }
        var keeper = selected[0];
        if (MessageBox.Show($"把选中的 {selected.Count} 条资料合并到《{keeper.Title}》？文件和标签会保留。", "确认合并", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        foreach (var item in selected.Skip(1))
        {
            foreach (var attachment in item.Attachments)
                if (!keeper.Attachments.Any(x => x.Hash == attachment.Hash && !string.IsNullOrEmpty(x.Hash))) keeper.Attachments.Add(attachment);
            keeper.Tags = keeper.Tags.Union(item.Tags, StringComparer.OrdinalIgnoreCase).ToList();
            keeper.People.AddRange(item.People.Where(p => !keeper.People.Any(x => x.Name.Equals(p.Name, StringComparison.OrdinalIgnoreCase) && x.Role == p.Role)));
            keeper.SearchTextValue += " " + item.SearchTextValue;
            _data.Items.Remove(item);
        }
        _selected = keeper;
        SaveData(); RefreshAll();
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (ItemsGrid == null) return;
        _mode = "Search";
        FilterItems();
    }

    private void SaveSearch_Click(object sender, RoutedEventArgs e)
    {
        var query = SearchBox.Text.Trim();
        if (query.Length == 0) { MessageBox.Show("先输入要保存的搜索词。", "保存搜索"); return; }
        var box = new TextBox { Text = query };
        var dlg = new Window { Title = "保存搜索", Width = 370, Height = 170, WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = this, ResizeMode = ResizeMode.NoResize, Content = BuildSaveSearchPanel(box) };
        if (dlg.ShowDialog() == true && !string.IsNullOrWhiteSpace(box.Tag?.ToString()))
        {
            _data.SavedSearches.Add(new SavedSearch { Name = box.Tag.ToString()!, Query = query, ReadingStatus = StatusFilter.SelectedItem?.ToString() == "全部状态" ? "" : StatusFilter.SelectedItem?.ToString() ?? "" });
            SaveData(); RefreshAll();
        }
    }
    private UIElement BuildSaveSearchPanel(TextBox input)
    {
        var name = new TextBox { Margin = new Thickness(0, 4, 0, 12), Text = SearchBox.Text };
        input.Tag = null;
        var ok = new Button { Content = "保存", Width = 80, IsDefault = true };
        ok.Click += (_, _) => { if (string.IsNullOrWhiteSpace(name.Text)) return; input.Tag = name.Text.Trim(); Window.GetWindow(ok)!.DialogResult = true; };
        return new StackPanel { Margin = new Thickness(22), Children = { new TextBlock { Text = "给这个动态搜索起个名字：" }, name, ok } };
    }
    private void SavedSearch_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (SavedSearchList.SelectedItem is SavedSearch saved)
        {
            SearchBox.Text = saved.Query;
            StatusFilter.SelectedItem = string.IsNullOrEmpty(saved.ReadingStatus) ? "全部状态" : saved.ReadingStatus;
            PageTitle.Text = saved.Name;
            _mode = "Search";
            FilterItems();
        }
    }

    private void Home_Click(object sender, RoutedEventArgs e) { SearchBox.Clear(); _mode = "Home"; RefreshAll(); }
    private void Library_Click(object sender, RoutedEventArgs e) { SearchBox.Clear(); _mode = "Library"; PageTitle.Text = "全部资料"; FilterItems(); }
    private void Review_Click(object sender, RoutedEventArgs e) { SearchBox.Clear(); _mode = "Review"; PageTitle.Text = "待确认建议"; FilterItems(); }

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu();
        var export = new MenuItem { Header = "导出资料库 JSON…" };
        export.Click += (_, _) => ExportData();
        var relocate = new MenuItem { Header = "重新定位缺失文件…" };
        relocate.Click += (_, _) => RelocateMissing();
        var about = new MenuItem { Header = "关于知库" };
        about.Click += (_, _) => MessageBox.Show("知库 0.1.0\n本地优先的论文与电子书管理工具。\n所有索引数据保存在此电脑。", "关于");
        menu.Items.Add(export); menu.Items.Add(relocate); menu.Items.Add(about);
        menu.PlacementTarget = sender as UIElement;
        menu.IsOpen = true;
    }

    private void ExportData()
    {
        var dialog = new SaveFileDialog { Filter = "JSON 备份 (*.json)|*.json", FileName = $"知库备份-{DateTime.Now:yyyyMMdd}.json" };
        if (dialog.ShowDialog() == true) File.WriteAllText(dialog.FileName, JsonSerializer.Serialize(_data, new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
    }

    private async void RelocateMissing()
    {
        var folder = new OpenFolderDialog { Title = "选择可能包含已移动文件的文件夹" };
        if (folder.ShowDialog() != true) return;
        var missing = _data.Items.SelectMany(i => i.Attachments.Select(a => (Item: i, File: a))).Where(x => !File.Exists(x.File.Path)).ToList();
        if (missing.Count == 0) { MessageBox.Show("没有缺失的文件。", "重新定位"); return; }
        var candidates = Directory.EnumerateFiles(folder.FolderName, "*.*", SearchOption.AllDirectories).Where(IsSupported).ToList();
        int found = 0;
        foreach (var file in candidates)
        {
            try
            {
                var hash = await Task.Run(() => HashFile(file));
                var match = missing.FirstOrDefault(x => x.File.Hash == hash);
                if (match.File != null) { match.File.Path = file; found++; missing.Remove(match); }
            }
            catch { }
        }
        SaveData(); RefreshAll();
        MessageBox.Show($"已找回 {found} 个文件。", "重新定位");
    }
}

public sealed class LibraryData
{
    public List<string> Folders { get; set; } = new();
    public List<ResourceItem> Items { get; set; } = new();
    public List<SavedSearch> SavedSearches { get; set; } = new();
}
public sealed class ResourceItem
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public int? Year { get; set; }
    public DateTime AddedAt { get; set; }
    public string ReadingStatus { get; set; } = "未读";
    public List<PersonRole> People { get; set; } = new();
    public List<string> Tags { get; set; } = new();
    public List<Attachment> Attachments { get; set; } = new();
    public List<Suggestion> Suggestions { get; set; } = new();
    public string AuthorsDisplay => string.Join(", ", People.Select(x => x.Name));
    public string TagsDisplay => string.Join(", ", Tags);
    public string AttachmentDisplay => Attachments.Count == 0 ? "—" : Attachments.Count == 1 ? Attachments[0].Format : $"{Attachments.Count} 个";
    [JsonIgnore]
    public string SearchText => string.Join(" ", new[] { Title, AuthorsDisplay, TagsDisplay, string.Join(" ", Attachments.Select(x => x.Path)), SearchTextValue }.Where(x => !string.IsNullOrEmpty(x)));
    public string SearchTextValue { get; set; } = "";
}
public sealed class Attachment { public string Path { get; set; } = ""; public string Hash { get; set; } = ""; public string Format { get; set; } = ""; public DateTime LastSeen { get; set; } }
public sealed class PersonRole { public string Name { get; set; } = ""; public string Role { get; set; } = "作者"; }
public sealed class Suggestion { public string Value { get; set; } = ""; public string Evidence { get; set; } = ""; public string Kind { get; set; } = "tag"; }
public sealed class SavedSearch { public string Name { get; set; } = ""; public string Query { get; set; } = ""; public string ReadingStatus { get; set; } = ""; }
public sealed class Extracted { public string? Title { get; set; } public string? Author { get; set; } public int? Year { get; set; } public string Text { get; set; } = ""; }

