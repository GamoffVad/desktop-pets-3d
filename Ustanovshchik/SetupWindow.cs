using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
namespace Ustanovshchik;

internal enum Page { Welcome, Options, Going, Done, Error, Leave, Leaving, Left }

/// <summary>The window: a painted night on the whole face of it, the words on its calm left side.</summary>
internal sealed class SetupWindow : Window
{
    private const double W = 1020, H = 680, Left_ = 52, Wide = 352; private readonly Places places; private readonly Box? box; private string? home; private readonly Wishes wishes; private readonly bool update; private bool settingsToo, notesToo, hadNotes; private string trouble = ""; private Page page, retry;
    private readonly Grid root = new() { Width = W, Height = H, ClipToBounds = true }, art = new(), words = new(); private readonly Dust dust = new(); private Image? shown; private readonly TranslateTransform drift = new(); private Way? way; private TextBlock? step, percent; private Push? halt; private CancellationTokenSource? stop; private bool busy, closing; private TimeSpan last; private Point lean; private readonly Dictionary<string, BitmapSource> pictures = new(); public int Code { get; private set; } = 2;

    public SetupWindow(Places places, Box? box, string? home)
    {
        this.places = places; this.box = box; this.home = home; wishes = box is null ? new() : Job.Now(places); update = box is not null && Job.Installed(places) is not null; Title = box is null ? "Удаление: " + Job.Title : "Установка: " + Job.Title; Icon = Look.Picture("icon.png"); WindowStyle = WindowStyle.SingleBorderWindow; ResizeMode = ResizeMode.CanMinimize; WindowStartupLocation = WindowStartupLocation.CenterScreen; Background = new SolidColorBrush(Look.Night); UseLayoutRounding = true; TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal); FontFamily = Look.Body;
        WindowChrome.SetWindowChrome(this, new WindowChrome { CaptionHeight = 0, ResizeBorderThickness = new(0), GlassFrameThickness = new(0, 0, 0, 1), CornerRadius = new(0), UseAeroCaptionButtons = false }); TaskbarItemInfo = new(); var area = SystemParameters.WorkArea; double k = Math.Min(1, Math.Min((area.Width - 24) / W, (area.Height - 16) / H)); Width = Math.Floor(W * k); Height = Math.Floor(H * k); if (k < 1) root.LayoutTransform = new ScaleTransform(k, k); // a small screen gets a smaller window, nothing is cut off
        art.RenderTransform = drift; art.IsHitTestVisible = false; root.Children.Add(art); root.Children.Add(new Border { IsHitTestVisible = false, Background = Shade() }); root.Children.Add(dust); root.Children.Add(words); var bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new(0, 12, 12, 0) }; bar.Children.Add(new Push("Свернуть", "low", Rank.Bare, () => WindowState = WindowState.Minimized, 40, 34)); bar.Children.Add(new Push("Закрыть", "shut", Rank.Bare, Close, 40, 34) { Margin = new(4, 0, 0, 0) }); foreach (UIElement b in bar.Children) b.Focusable = false; root.Children.Add(bar);
        var mark = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(Left_, 26, 0, 0), VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Left, IsHitTestVisible = false }; var small = new Image { Source = Look.Picture("icon.png", 60), Width = 24, Height = 24 }; RenderOptions.SetBitmapScalingMode(small, BitmapScalingMode.HighQuality); mark.Children.Add(small); mark.Children.Add(new TextBlock { Text = box is null ? "Удаление питомцев" : "Установка питомцев", Foreground = Look.Dim, FontSize = 13, Margin = new(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }); root.Children.Add(mark);
        Content = root; root.Background = Brushes.Transparent; root.MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed && e.OriginalSource is not (Push or Choice)) DragMove(); }; root.MouseMove += (_, e) => { var p = e.GetPosition(root); lean = new((p.X / W - .5) * 2, (p.Y / H - .5) * 2); }; root.MouseLeave += (_, _) => lean = default;
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { if (page == Page.Options) Show(Page.Welcome); else if (page == Page.Going) GiveUp(); else if (!busy) Close(); e.Handled = true; } }; SourceInitialized += (_, _) => { int round = 2, dark = 1; var h = new WindowInteropHelper(this).Handle; Shell.DwmSetWindowAttribute(h, 33, ref round, 4); Shell.DwmSetWindowAttribute(h, 20, ref dark, 4); }; CompositionTarget.Rendering += Frame; Closed += (_, _) => CompositionTarget.Rendering -= Frame; Show(box is null ? Page.Leave : Page.Welcome);
    }
    private static Brush Shade() { var g = new LinearGradientBrush { StartPoint = new(0, 0), EndPoint = new(1, 0) }; g.GradientStops.Add(new(Look.Rgb(0x061220, .78), 0)); g.GradientStops.Add(new(Look.Rgb(0x061220, .55), .3)); g.GradientStops.Add(new(Look.Rgb(0x061220, 0), .52)); g.Freeze(); return g; }

    // ---------------------------------------------------------------- pages
    private void Show(Page p)
    {
        page = p; way = null; step = percent = null; halt = null; var s = new Grid { Width = Wide, Margin = new(Left_, 0, 0, 0), HorizontalAlignment = HorizontalAlignment.Left }; var top = new StackPanel { Margin = new(0, 150, 0, 0), VerticalAlignment = VerticalAlignment.Top }; var low = new StackPanel { Margin = new(0, 0, 0, 84), VerticalAlignment = VerticalAlignment.Bottom }; s.Children.Add(top); s.Children.Add(low);
        void Head(string t) => top.Children.Add(new TextBlock { Text = t, FontFamily = Look.Head, FontSize = 40, FontWeight = FontWeights.SemiBold, LineHeight = 46, LineStackingStrategy = LineStackingStrategy.BlockLineHeight, Foreground = Look.White, TextWrapping = TextWrapping.Wrap, Margin = new(-2, 0, 0, 0) }); TextBlock Say(string t, Panel to, Brush? b = null, double size = 16, double gap = 16) { var x = new TextBlock { Text = t, FontSize = size, LineHeight = size * 1.5, LineStackingStrategy = LineStackingStrategy.BlockLineHeight, Foreground = b ?? Look.Soft, TextWrapping = TextWrapping.Wrap, MaxWidth = 326, HorizontalAlignment = HorizontalAlignment.Left, Margin = new(0, gap, 0, 0) }; to.Children.Add(x); return x; }
        Push Row(params Push[] all) { var r = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left }; foreach (var b in all) { if (r.Children.Count > 0) b.Margin = new(10, 0, 0, 0); r.Children.Add(b); } low.Children.Add(r); return all[0]; } UIElement? first = null; string picture;
        switch (p)
        {
            case Page.Welcome:
                picture = "welcome.jpg"; Head("Двадцатка,\nНавигатор\nи Ровер"); Say(update ? "Питомцы уже живут на этом компьютере. Обновление сохранит их настройки и\u00A0ваши заметки." : "Три робота поселятся на рабочем столе. Двое шалят, Ровер сохраняет спокойствие, и все они следят за\u00A0мышкой.", top); first = Row(new Push(update ? "Обновить" : "Установить", "box", Rank.Main, Start), new Push("Настроить", "tune", Rank.Quiet, () => Show(Page.Options))); { var v = Say($"Версия {box!.Version}, займёт {Job.Mb(box.Size)}", s, Look.Dim, 13); v.VerticalAlignment = VerticalAlignment.Bottom; v.Margin = new(0, 0, 0, 46); } break;
            case Page.Options:
            {
                Push? go = null; picture = "place.jpg"; Head("Где им жить?"); var note = new TextBlock { FontSize = 13, LineHeight = 19, Foreground = Look.Dim, TextWrapping = TextWrapping.Wrap, Margin = new(2, 8, 0, 14), MinHeight = 38 }; var path = new TextBlock { FontSize = 14, Foreground = Look.White, TextTrimming = TextTrimming.None, VerticalAlignment = VerticalAlignment.Center, Margin = new(13, 0, 8, 0) }; var folder = new Border { Height = 44, CornerRadius = new(10), Background = Look.B(0x0E1B28, .58), BorderBrush = Look.B(0x5CD8FA, .24), BorderThickness = new(1), Margin = new(0, 18, 0, 0) }; var line = new DockPanel(); var pick = new Push("Изменить", null, Rank.Quiet, () => { if (Shell.PickFolder(new WindowInteropHelper(this).Handle, "Где поселить питомцев", wishes.Folder) is { } f) { wishes.Folder = f; Where(); } }, 84, 30) { Margin = new(0, 0, 6, 0) }; DockPanel.SetDock(pick, Dock.Right); line.Children.Add(pick); line.Children.Add(path); folder.Child = line; top.Children.Add(folder); top.Children.Add(note);
                void Where() { try { wishes.Folder = Job.Tidy(wishes.Folder); long free = Job.Free(wishes.Folder); note.Text = $"Нужно {Job.Mb(box!.Size)}" + (free >= 0 ? $", свободно {Job.Mb(free)}" : ""); note.Foreground = Look.Dim; if (go is not null) go.IsEnabled = true; } catch (Trouble t) { note.Text = t.Message; note.Foreground = Look.B(0xFFB05C); if (go is not null) go.IsEnabled = false; } path.Text = Short(wishes.Folder, Wide - 84 - 31); path.ToolTip = wishes.Folder; AutomationProperties.SetName(path, wishes.Folder); }
                top.Children.Add(new Choice("Значок на рабочем столе", wishes.Desktop, v => wishes.Desktop = v)); top.Children.Add(new Choice("Место в меню «Пуск»", wishes.Menu, v => wishes.Menu = v)); top.Children.Add(new Choice("Запускать вместе с Windows", wishes.Autostart, v => wishes.Autostart = v)); go = new Push(update ? "Обновить" : "Установить", "box", Rank.Main, Start); first = Row(go, new Push("Назад", "back", Rank.Quiet, () => Show(Page.Welcome))); Where(); break;
            }
            case Page.Going or Page.Leaving:
                picture = p == Page.Going ? "road.jpg" : "bye.jpg"; Head(p == Page.Going ? "Уже едут" : "Собирают вещи"); step = Say("Проверяю место на диске", top, gap: 10); way = new Way { Margin = new(0, 12, 0, 0) }; top.Children.Add(way); percent = Say("0 %", top, Look.Dim, 14, 8); if (p == Page.Going) first = halt = Row(new Push("Отменить", null, Rank.Quiet, GiveUp)); break;
            case Page.Done:
                picture = "done.jpg"; Head("Они дома!"); Say("Щёлкните питомца правой кнопкой, чтобы открыть его меню. Там заметки, размер, настроение и\u00A0общие сценки.", top); Say("Спрятать всех и позвать обратно можно значком у часов.", top, gap: 10); first = Row(new Push("Запустить питомцев", "play", Rank.Main, () => { try { Job.Launch(home!, places); } catch (Exception e) when (e is System.ComponentModel.Win32Exception or IOException) { Fail("Питомцы не запустились: " + e.Message, Page.Done); return; } Close(); }), new Push("Закрыть", null, Rank.Quiet, Close)); break;
            case Page.Error:
                picture = "place.jpg"; Head("Не получилось"); Say(trouble, top); Say("На компьютере всё осталось как было.", top, Look.Dim, 14, 10); first = Row(new Push("Ещё раз", "again", Rank.Main, () => { if (retry == Page.Going) Start(); else if (retry == Page.Leaving) Leave(); else Show(retry); }), retry == Page.Going ? new Push("Другая папка", "folder", Rank.Quiet, () => Show(Page.Options)) : new Push("Закрыть", null, Rank.Quiet, Close)); break;
            case Page.Leave:
                picture = "bye.jpg"; Head("Пора прощаться?"); Say("Двадцатка, Навигатор и Ровер уедут с этого компьютера. Позвать их обратно можно тем же установщиком.", top); hadNotes = Job.Notes(places).Count > 0; top.Children.Add(new Choice("Забыть и мои настройки", settingsToo, v => settingsToo = v) { Margin = new(0, 22, 0, 0) }); if (hadNotes) { var warn = new TextBlock { FontSize = 13, LineHeight = 19, TextWrapping = TextWrapping.Wrap, Margin = new(2, 8, 0, 0) }; void Tell(bool gone) { notesToo = gone; warn.Text = gone ? "Заметки и их копии удалятся насовсем, вернуть их не получится." : "Заметки останутся на компьютере."; warn.Foreground = gone ? Look.B(0xFFB05C) : Look.Dim; } top.Children.Add(new Choice("Удалить и мои заметки", notesToo, Tell) { Margin = new(0, 6, 0, 0) }); top.Children.Add(warn); Tell(notesToo); } first = Row(new Push("Удалить", "gone", Rank.Main, Leave), new Push("Пусть живут", "heart", Rank.Quiet, Close)); break;
            default:
                picture = "bye.jpg"; Head("До встречи!"); Say(trouble.Length > 0 ? trouble : new { settingsToo, hadNotes, notesToo } switch { { settingsToo: true, hadNotes: true, notesToo: true } => "Питомцы удалены вместе с\u00A0настройками и\u00A0заметками.", { settingsToo: true, hadNotes: true } => "Питомцы и\u00A0настройки удалены. Заметки сохранены: если питомцы вернутся, они их найдут.", { settingsToo: true } => "Питомцы удалены вместе с\u00A0настройками.", { hadNotes: true, notesToo: true } => "Питомцы и\u00A0заметки удалены. Настройки сохранены.", { hadNotes: true } => "Питомцы удалены. Настройки и\u00A0заметки сохранены: если питомцы вернутся, всё будет как прежде.", _ => "Питомцы удалены. Настройки сохранены: если они вернутся, всё будет как прежде." }, top); first = Row(new Push("Закрыть", null, Rank.Main, Close)); break;
        }
        foreach (UIElement old in words.Children.Cast<UIElement>().ToArray()) { old.IsHitTestVisible = false; if (!Look.Motion) { words.Children.Remove(old); continue; } var a = new DoubleAnimation(0, TimeSpan.FromMilliseconds(130)); a.Completed += (_, _) => words.Children.Remove(old); old.BeginAnimation(OpacityProperty, a); }
        words.Children.Add(s); if (Look.Motion && IsLoaded) { var slide = new TranslateTransform(0, 14); s.RenderTransform = slide; s.Opacity = 0; var ease = new CubicEase { EasingMode = EasingMode.EaseOut }; var late = TimeSpan.FromMilliseconds(110); s.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(260)) { BeginTime = late, EasingFunction = ease }); slide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(320)) { BeginTime = late, EasingFunction = ease }); }
        Paint(picture); if (first is not null) { var f = first; if (IsLoaded) Dispatcher.BeginInvoke(new Action(() => f.Focus()), System.Windows.Threading.DispatcherPriority.Loaded); else Loaded += (_, _) => { if (page == p) f.Focus(); }; }
        TaskbarItemInfo.ProgressState = p is Page.Going or Page.Leaving ? TaskbarItemProgressState.Normal : p == Page.Error ? TaskbarItemProgressState.Error : TaskbarItemProgressState.None; if (p == Page.Error) TaskbarItemInfo.ProgressValue = 1;
    }
    /// <summary>A long path loses its middle, never its end.</summary>
    private string Short(string s, double wide) { double Of(string x) => Look.Words(x, 14, Look.White, FontWeights.Normal, Look.Body).Width; if (Of(s) <= wide) return s; for (int cut = s.Length / 3; cut > 3; cut--) for (int tail = s.Length - cut; tail > 0; tail--) { string t = s.Substring(0, 3) + "…" + s.Substring(s.Length - tail); if (Of(t) <= wide) return t; } return s; }

    private void Paint(string name)
    {
        if (shown?.Tag as string == name) return; if (!pictures.TryGetValue(name, out var b)) pictures[name] = b = Look.Picture(name); var i = new Image { Source = b, Stretch = Stretch.UniformToFill, Tag = name, Margin = new(-14) }; RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality); art.Children.Add(i); var before = shown; shown = i; if (before is null) return; if (!Look.Motion || !IsLoaded) { art.Children.Remove(before); return; }
        i.Opacity = 0; var a = new DoubleAnimation(1, TimeSpan.FromMilliseconds(520)) { EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } }; a.Completed += (_, _) => art.Children.Remove(before); i.BeginAnimation(OpacityProperty, a);
    }
    private void Frame(object? o, EventArgs e)
    {
        var now = ((RenderingEventArgs)e).RenderingTime; double dt = Math.Min(.05, (now - last).TotalSeconds); if (dt < .007) return; last = now; if (WindowState == WindowState.Minimized && way is null) return;
        if (Look.Motion) { dust.Tick(dt); double k = 1 - Math.Exp(-dt * 3); drift.X += (-9 * lean.X - drift.X) * k; drift.Y += (-6 * lean.Y - drift.Y) * k; } if (way is { } w) { percent!.Text = $"{Math.Round(w.Shown * 100)} %"; TaskbarItemInfo.ProgressValue = w.Shown; w.Tick(dt); /* may turn the page */ }
    }

    // ---------------------------------------------------------------- work
    private void Run(Page p, Page next, Action<Action<double, string>> work)
    {
        busy = true; Show(p); var w = way!; var words_ = step!; double seen = -1; string said = "";
        void Tell(double v, string t) { if (v - seen < .004 && t == said && v < 1) return; seen = v; said = t; Dispatcher.BeginInvoke(new Action(() => { if (stop is { IsCancellationRequested: true } && v < Job.NoWayBack) return; w.Goal = v; words_.Text = t; if (v >= Job.NoWayBack && way == w && halt is not null) halt.IsEnabled = false; })); }
        w.Arrived += () => { busy = false; Code = 0; if (closing) Close(); else Show(next); };
        Task.Run(() => { try { work(Tell); } catch (OperationCanceledException) { Dispatcher.BeginInvoke(new Action(() => { busy = false; if (closing) Close(); else Show(Page.Welcome); })); } catch (Exception e) { Dispatcher.BeginInvoke(new Action(() => Fail(e is Trouble ? e.Message : "Неожиданная ошибка: " + e.Message, p))); } });
    }
    private void Fail(string what, Page p) { busy = false; Code = 1; trouble = what; retry = p; if (closing) Close(); else Show(Page.Error); }
    private void Start() { if (busy) return; stop = new(); Run(Page.Going, Page.Done, tell => home = Job.Install(box!, places, wishes, tell, stop.Token)); }
    private void Leave() { if (busy) return; stop = null; trouble = ""; bool all = settingsToo, words_ = notesToo; Run(Page.Leaving, Page.Left, tell => { int left = Job.Remove(home!, places, all, words_, tell); if (left > 0) trouble = $"Питомцы удалены, но файлы, занятые другой программой, остались: {left}. Их можно удалить вручную из папки {home}."; }); }
    private void GiveUp() { if (stop is { IsCancellationRequested: false } && busy && halt is { IsEnabled: true }) { halt.IsEnabled = false; stop.Cancel(); if (step is not null) step.Text = "Останавливаю"; } }
    protected override void OnClosing(System.ComponentModel.CancelEventArgs e) { base.OnClosing(e); if (busy) { e.Cancel = true; closing = true; GiveUp(); } }

    private static IEnumerable<Push> Buttons(DependencyObject o) { if (o is Push b) yield return b; for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) foreach (var x in Buttons(VisualTreeHelper.GetChild(o, i))) yield return x; }
    /// <summary>For the tests: every page as a picture, on an ordinary and on a sharp screen.</summary>
    public int Pages(string dir)
    {
        Directory.CreateDirectory(dir); Look.Motion = false; trouble = "На диске не хватает места: нужно 266 МБ, свободно 120 МБ."; retry = Page.Going; root.LayoutTransform = null; Content = null;
        foreach (Page p in Enum.GetValues(typeof(Page))) { if (box is null != p is Page.Leave or Page.Leaving or Page.Left) continue; if (p == Page.Left) trouble = ""; Show(p); if (way is { } w) { w.Shown = w.Goal = .46; percent!.Text = "46 %"; step!.Text = p == Page.Going ? "Распаковываю файлы" : "Убираю файлы"; } if (p == Page.Done) foreach (var b in Buttons(words)) b.Lit(); for (int i = 0; i < 90; i++) dust.Tick(.05); root.Measure(new(W, H)); root.Arrange(new(0, 0, W, H)); root.UpdateLayout(); foreach (double k in new[] { 1, 1.5 }) { var t = new RenderTargetBitmap((int)(W * k), (int)(H * k), 96 * k, 96 * k, PixelFormats.Pbgra32); t.Render(root); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(t)); using var f = File.Create(Path.Combine(dir, $"{p}_{k * 100:0}.png")); e.Save(f); } }
        return 0;
    }
}
