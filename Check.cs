using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Collections.Generic;
using System.Windows.Threading;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;

class Check
{
    static void Expect(bool ok, string what)
    {
        if (!ok)
            throw new Exception(what);
        Console.WriteLine("PASS " + what);
    }
    static void FixedReminderTests()
    {
        var alarm = new DateTime(2026, 4, 15, 18, 0, 0);
        var item = new Entry { Title = "每日总结", Start = Entry.Day(alarm.AddDays(-2)),
                               Minute = 18 * 60, Daily = true, FixedDaily = true };
        Expect(item.Due(alarm.AddSeconds(-1)) == null && item.Next(alarm.AddHours(-8)) == alarm,
               "fixed time shown before 18:00");
        Expect(item.Due(alarm) == alarm && item.Due(alarm.AddSeconds(59)) == alarm,
               "fixed time fires inside chosen minute");
        Expect(item.Due(alarm.AddMinutes(1)) == null && item.Next(alarm.AddHours(1)) == alarm.AddDays(1),
               "no late catch-up or repeated interval");
        item.Toggle(alarm.AddHours(-2));
        Expect(item.Done.Single() == Entry.Day(alarm) && item.Due(alarm) == null &&
               item.Next(alarm.AddHours(-1)) == alarm.AddDays(1), "early check belongs to today");
        Expect(!item.Finished(alarm.Date.AddDays(1)) && item.Due(alarm.AddDays(1)) == alarm.AddDays(1),
               "fixed check resets at midnight");
        item.Toggle(alarm.AddHours(-1));
        item.Last = Entry.Key(alarm);
        Expect(item.Due(alarm.AddSeconds(10)) == null && item.Next(alarm) == alarm.AddDays(1),
               "fixed once per day");
        var later = new Entry { Daily = true, FixedDaily = true, Start = item.Start, Minute = 1200 };
        later.CarryLastFrom(item);
        Expect(later.Due(alarm.AddHours(2)) == null, "editing a fired alarm does not resend today");
        var midnight = new Entry { Daily = true, FixedDaily = true, Start = Entry.Day(alarm.AddDays(1)) };
        Expect(midnight.Next(alarm) == alarm.Date.AddDays(1) && midnight.Due(alarm.Date) == null &&
               midnight.Due(alarm.Date.AddDays(1)) == alarm.Date.AddDays(1), "first day and midnight");
    }
    [STAThread]
    public static void Main()
    {
        FixedReminderTests();
        var now = new DateTime(2026, 4, 15, 9, 0, 0);
        var start = now.AddHours(8).AddMinutes(47);
        var half =
            new Entry { Title = "样例", Minute = 17 * 60 + 47, Start = Entry.Day(start), IntervalMinutes = 30 };
        Expect(half.Due(start.AddMinutes(29)) == null && half.Next(start) == start.AddMinutes(30),
               "17:47 plus 30 minutes gives 18:17");
        half.Last = Entry.Key(half.Due(start.AddMinutes(30)).Value);
        Expect(half.Due(start.AddMinutes(59)) == null && half.Next(start.AddMinutes(45)) == start.AddHours(1),
               "30 minutes deduplicated");
        half.IntervalMinutes = 45;
        Expect(half.Due(start.AddMinutes(45)) == start.AddMinutes(45), "edited interval anchored to start");
        half.Toggle(start.AddMinutes(46));
        Expect(!half.Due(start.AddMinutes(90)).HasValue, "custom repeat stops after completion");
        var odd = new Entry { Daily = true, Minute = 23 * 60 + 50, Start = Entry.Day(now), IntervalMinutes = 47 };
        var nextDay = now.Date.AddDays(1);
        Expect(odd.Next(now.Date.AddHours(23).AddMinutes(50)) == nextDay.AddMinutes(37),
               "midnight custom interval");
        odd.Last = Entry.Key(odd.Due(nextDay.AddHours(23).AddMinutes(49)).Value);
        Expect(odd.Next(nextDay.AddHours(23).AddMinutes(49)) == nextDay.AddDays(1).AddMinutes(37),
               "non-divisor resets on new occurrence");
        var item = new Entry { Daily = true, Title = "晨读", Minute = 540, Start = Entry.Day(now) };
        Expect(item.Due(now.AddMinutes(59)) == null, "no early reminder");
        Expect(item.Due(now.AddHours(1)) == now.AddHours(1), "first hour");
        item.Last = Entry.Key(now.AddHours(1));
        Expect(item.Due(now.AddMinutes(119)) == null, "no duplicates after restart");
        Expect(item.Due(now.AddHours(2)) == now.AddHours(2), "hourly");
        Expect(item.Due(now.AddMinutes(248)) == now.AddHours(4), "resume once");
        item.Toggle(now);
        Expect(!item.Due(now.AddHours(2)).HasValue, "stop after completion");
        Expect(item.Due(now.AddDays(1).AddHours(1)).HasValue, "new day");
        var late = new Entry { Title = "晚间复盘", Start = Entry.Day(now), Daily = true, Minute = 1410 };
        var midnight = now.Date.AddDays(1).AddMinutes(30);
        Expect(late.Due(midnight) == midnight, "23:30 task can notify at 00:30");
        late.Toggle(midnight);
        Expect(late.Finished(midnight) && !late.Finished(midnight.Date.AddMinutes(1410)),
               "roll over at next daily start");
        Expect(late.Due(midnight.AddDays(1)) == midnight.AddDays(1), "next evening");
        var future = new Entry { Start = Entry.Day(now.AddDays(1)), Minute = 100 };
        Expect(!future.Today(now) && future.Due(now) == null, "future task");
        item.Daily = false;
        Expect(!item.Due(now.AddDays(2)).HasValue, "completed non-recurring stays completed");
        item.Toggle(now);
        Expect(item.Due(now.AddDays(1)).HasValue, "undo");
        item.Remind = false;
        Expect(!item.Due(now.AddDays(1)).HasValue, "disabled");
        var book = new Notebook();
        book.Items.Add(item);
        book.ProtectedToken = Notebook.Protect("fake-test-value");
        Directory.CreateDirectory("work");
        string path = Path.GetFullPath("work/test.json");
        File.WriteAllText(
            path, "{\"Items\":[{\"Title\":\"旧任务\",\"Minute\":540,\"Start\":\"2026-04-15\",\"Done\":[]}]}");
        var legacy = Notebook.Load(path).Items.Single();
        Expect(legacy.IntervalMinutes == 60 && legacy.Next(now) == now.AddHours(1),
               "v1.1 data loads with hourly default");
        File.WriteAllText(path, "{\"Items\":[{\"Title\":\"旧定点\",\"Minute\":1042,\"Start\":\"2026-04-15\"," +
            "\"Daily\":true,\"FixedDaily\":true,\"Done\":[]}]}");
        var oldAlarm = Notebook.Load(path).Items.Single();
        Expect(oldAlarm.AlarmMinute == 1042 && oldAlarm.Next(now) == now.Date.AddMinutes(1042),
               "v1.5 fixed reminder keeps its exact minute");
        oldAlarm.Minute = 1080;
        oldAlarm.AlarmMinute = 1050;
        var day = now.Date;
        Expect(oldAlarm.Begins(day) == day && oldAlarm.Today(day) &&
               oldAlarm.Due(day.AddMinutes(1050)) == day.AddMinutes(1050) &&
               oldAlarm.Due(day.AddMinutes(1080)) == null, "all-day reminder independent of start time");
        oldAlarm.Toggle(day.AddMinutes(1));
        Expect(oldAlarm.Due(day.AddMinutes(1050)) == null && oldAlarm.Finished(day.AddHours(21)) &&
               !oldAlarm.Finished(day.AddDays(1)), "complete any time from midnight");
        book.Save(path);
        book.Save(path);
        Expect(!File.ReadAllText(path).Contains("fake-test-value") &&
                   Notebook.Load(path).ReadToken() == "fake-test-value",
               "DPAPI");
        Expect(Notebook.Load(path).Items.Single().Title == item.Title, "local storage");
        Expect(!WeChat.Message(book.Items, true, now).Contains(item.Title), "private mode");
        Expect(WeChat.Result("{\"code\":200}").StartsWith("已受理") &&
                   !WeChat.Result("{\"code\":905}").StartsWith("已受理"),
               "PushPlus response");
        var app = new Application();
        try { global::Main.VisualTest(path); }
        catch (Exception ex)
        {
            var error = ex.GetBaseException();
            Console.Error.WriteLine(error.Message + " " + error.StackTrace);
            Environment.ExitCode = 1;
        }
        app.Shutdown();
    }
}
partial class Main
{
    static byte[] Render(FrameworkElement v, int w, int h)
    {
        v.Measure(new Size(w, h));
        v.Arrange(new Rect(0, 0, w, h));
        v.UpdateLayout();
        int ratio = w == 128 || w == 800 ? 1 : 2;
        var target = new RenderTargetBitmap(w * ratio, h * ratio, 96 * ratio, 96 * ratio, PixelFormats.Pbgra32);
        target.Render(v);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(target));
        using (var ms = new MemoryStream())
        {
            encoder.Save(ms);
            return ms.ToArray();
        }
    }
    void Shot(string name, int w = 960, int h = 704)
    {
        File.WriteAllBytes("work/" + name + ".png", Render(root, w, h));
    }
    static IEnumerable<T> Nodes<T>(DependencyObject parent)
        where T : FrameworkElement
    {
        for (int j = 0; j < VisualTreeHelper.GetChildrenCount(parent); j++)
        {
            var node = VisualTreeHelper.GetChild(parent, j);
            if (node is T)
                yield return (T)node;
            foreach (var child in Nodes<T>(node))
                yield return child;
        }
    }
    void ClickEditor(string name)
    {
        UpdateLayout();
        Nodes<Button>(editorHost)
            .First(b => AutomationProperties.GetName(b) == name)
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        UpdateLayout();
    }
    void CheckTargets()
    {
        UpdateLayout();
        var first = rows.Children.OfType<Grid>().First();
        if (rows.Children.OfType<Grid>().Any(row => row.ContextMenu == null || row.ContextMenu.Items.Count != 2))
            throw new Exception("Missing task actions on page " + page);
        var label = Nodes<Button>(first).Single(x => AutomationProperties.GetName(x) == "编辑任务");
        if (label.ActualWidth < 15 || label.ActualWidth > 180)
            throw new Exception("The task title button extends into blank space");
        foreach (var pt in new[] { new Point(first.ActualWidth - 145, 18), new Point(first.ActualWidth - 135, 54),
                                   new Point(first.ActualWidth - 7, 14) })
        {
            var v = first.InputHitTest(pt) as DependencyObject;
            for (; v != null && v != first; v = VisualTreeHelper.GetParent(v))
                if (v is Button)
                    throw new Exception("Unexpected button on empty space, page " + page);
        }
        Console.WriteLine("PASS task name and blank hit areas on page " + page);
    }
    void CheckActions()
    {
        var row = rows.Children.OfType<Grid>().ElementAt(1);
        var adjust = Nodes<Button>(row).Single(b => AutomationProperties.GetName(b) == "修改提醒间隔");
        var shade = (Border)adjust.Parent;
        var stub = (Border)shade.Parent;
        stub.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.MouseEnterEvent });
        if (shade.Background == null || shade.ActualWidth != 112 || shade.ActualHeight != row.ActualHeight ||
            shade.CornerRadius != stub.CornerRadius)
            throw new Exception("Hover should cover the entire stub");
        Shot("hover");
        stub.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.MouseLeaveEvent });
        if (shade.Background != null)
            throw new Exception("Hover not cleared");
        var actions = row.ContextMenu;
        actions.PlacementTarget = row;
        actions.IsOpen = true;
        Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate {}));
        File.WriteAllBytes("work/menu.png", Render(actions, (int)actions.ActualWidth, (int)actions.ActualHeight));
        actions.IsOpen = false;
        ((MenuItem)actions.Items[0]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        if (editing != book.Items[1])
            throw new Exception("Context menu edited the wrong task");
        draft.Text = "取快递和信件";
        ClickEditor("删除任务");
        Shot("delete");
        if (modal == null || !Nodes<TextBlock>(modal).Any(t => t.Text == editing.Title))
            throw new Exception("Missing task title in confirmation");
        RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(this), 0, Key.Escape)
                   { RoutedEvent = Keyboard.PreviewKeyDownEvent });
        if (modal != null || draft.Text != "取快递和信件" || book.Items.Count != 4)
            throw new Exception("Escape lost the draft");
        ResetEditor();
        Console.WriteLine("PASS full stub hover, menu edit, delete dialog and Escape");
    }
    void CheckDelete()
    {
        Go(0);
        var target = book.Items.Last();
        target.Done.Add(Entry.Day(DateTime.Today.AddDays(-1)));
        var other = book.Items.First();
        Edit(other);
        draft.Text = "保留这次修改";
        UpdateLayout();
        var row = rows.Children.OfType<Grid>().Single(g => Nodes<TextBlock>(g).Any(t => t.Text == target.Title));
        var remove = (MenuItem)row.ContextMenu.Items[1];
        Action open = () => remove.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Action<string> choose = name =>
        {
            UpdateLayout();
            Nodes<Button>(modal).Single(b => AutomationProperties.GetName(b) == name)
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        };
        open();
        Shot("delete-daily", 800, 560);
        if (!Nodes<TextBlock>(modal).Any(t => t.Text.Contains("1 条完成记录")))
            throw new Exception("Missing daily history count");
        choose("取消删除");
        if (modal != null || !book.Items.Contains(target))
            throw new Exception("Cancel removed a task");
        open();
        modal.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left)
                         { RoutedEvent = MouseLeftButtonDownEvent });
        if (modal != null || !book.Items.Contains(target))
            throw new Exception("Cancel on backdrop");
        open();
        choose("确认删除");
        if (book.Items.Contains(target) || Notebook.Load(file).Items.Any(t => t.Title == target.Title) ||
            editing != other || draft.Text != "保留这次修改")
            throw new Exception("Delete affected another task");
        ClickEditor("删除任务");
        choose("确认删除");
        if (editing != null || book.Items.Contains(other) || modal != null)
            throw new Exception("Deleted task still being edited");
        Console.WriteLine("PASS right-click delete, cancel, backdrop, history count, persistence and separate draft");
    }
    void CheckHint(TextBox field)
    {
        UpdateLayout();
        var hint = ((Grid)field.Parent).Children.OfType<TextBlock>().Single();
        var caret = field.GetRectFromCharacterIndex(0);
        double gap = hint.TranslatePoint(new Point(), field).X - caret.X - SystemParameters.CaretWidth;
        if (caret.IsEmpty || gap < 3 || !hint.IsVisible)
            throw new Exception("Caret and placeholder overlap: " + gap);
        field.Text = "测";
        if (hint.Visibility != Visibility.Collapsed)
            throw new Exception("Placeholder visible with text");
        field.Clear();
        if (hint.Visibility != Visibility.Visible)
            throw new Exception("Placeholder not restored");
        Console.WriteLine("PASS " + AutomationProperties.GetName(field) + " placeholder, caret gap " + gap);
    }
    void CheckPopup()
    {
        UpdateLayout();
        var picker = draftDay;
        var selectedDay = DateTime.Today.AddDays(DateTime.Today.Day > 7 ? -5 : 5);
        picker.SelectedDate = selectedDay;
        picker.DisplayDate = selectedDay;
        picker.IsDropDownOpen = true;
        Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate {}));
        var popup = (Popup)picker.Template.FindName("PART_Popup", picker);
        var cal = (Calendar)popup.Child;
        cal.UpdateLayout();
        var corner = cal.PointToScreen(new Point());
        var end = cal.PointToScreen(new Point(cal.ActualWidth, cal.ActualHeight));
        var screen = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)corner.X, (int)corner.Y));
        if (!popup.IsOpen || corner.X < screen.Bounds.Left || corner.Y < screen.Bounds.Top ||
            end.X > screen.Bounds.Right + 1 || end.Y > screen.Bounds.Bottom + 1)
            throw new Exception("Date popup exceeds screen bounds: " + corner + " to " + end);
        Action<string> shot = name =>
        {
            cal.UpdateLayout();
            File.WriteAllBytes("work/" + name + ".png", Render(cal, (int)cal.ActualWidth, (int)cal.ActualHeight));
        };
        Action<string> click = name =>
        {
            Nodes<Button>(cal).Single(b => b.Name == name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            cal.UpdateLayout();
        };
        shot("datepicker");
        var days = Nodes<CalendarDayButton>(cal).ToArray();
        if (days.Length != 42 || days.Any(b => b.ActualWidth < 35 || b.ActualHeight < 32) ||
            (DateTime)days.Single(b => b.IsSelected).DataContext != selectedDay)
            throw new Exception("Date picker day size or selection");
        click("PART_NextButton");
        if (cal.DisplayDate.Month != selectedDay.AddMonths(1).Month || picker.SelectedDate != selectedDay)
            throw new Exception("Month navigation changed the task");
        click("PART_PreviousButton");
        click("PART_HeaderButton");
        shot("monthpicker");
        if (days.Any(b => b.IsVisible) || Nodes<CalendarButton>(cal).Count(b => b.IsVisible) != 12)
            throw new Exception("Month chooser not visible");
        click("PART_HeaderButton");
        shot("yearpicker");
        if (cal.DisplayMode != CalendarMode.Decade || days.Any(b => b.IsVisible))
            throw new Exception("Date picker decade view");
        click("TodayButton");
        if (picker.IsDropDownOpen || picker.SelectedDate != DateTime.Today)
            throw new Exception("Today shortcut");
        picker.IsDropDownOpen = true;
        Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate {}));
        var day = days.Single(b => (DateTime)b.DataContext == selectedDay);
        if (!day.IsVisible)
            throw new Exception("Day view not restored");
        day.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if (picker.SelectedDate != selectedDay)
            throw new Exception("Day click did not change selection");
        picker.IsDropDownOpen = true;
        Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate {}));
        cal.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(cal), 0, Key.Escape)
                       { RoutedEvent = Keyboard.PreviewKeyDownEvent });
        if (picker.IsDropDownOpen || draftDay != picker || !HasOpenEditor())
            throw new Exception("Escape should only dismiss the popup");
        Console.WriteLine("PASS calendar screen fit, selection, month/year navigation, today and Escape");
    }
    void JournalTest()
    {
        Width = 960;
        Height = 704;
        plans = null;
        string testFile = JournalFile;
        Notebook.WriteLocal(testFile, new List<JournalPlan>());
        int taskCount = book.Items.Count;
        DateTime today = DateTime.Today;
        string key = Entry.Day(today);
        string yesterday = Entry.Day(today.AddDays(-1));
        Action<string> press = name =>
        {
            UpdateLayout();
            var button = Nodes<Button>(root).First(b => b.IsVisible && AutomationProperties.GetName(b) == name);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            UpdateLayout();
        };
        Func<TextBox> note = () =>
        {
            UpdateLayout();
            return Nodes<TextBox>(journalHost).Single(b => AutomationProperties.GetName(b) == "每日手记");
        };
        press("手记");
        Shot("journal-empty");
        journalTool.Text = "读完《小王子》";
        press("创建计划");
        note().Text = "读到小王子和狐狸告别。";
        press("新建计划");
        journalTool.Text = "学习 Java";
        press("创建计划");
        var java = plan;
        if (note().Text != "" || plan.Title != "学习 Java")
            throw new Exception("Journal plan creation");
        note().Text = "今天用 ArrayList 写了一个小书架。\r\n能按书名查找，也能把读过的书移到另一个列表。";
        press("任务  0/0");
        foreach (var task in new[] { "写一个图书管理小程序", "用 HashMap 做索引", "把图书数据写入文件" })
        {
            journalTool.Text = task;
            press("保存计划任务");
        }
        press("标为完成");
        if (java.Tasks[0].Done != key || java.CountText() != "1/3" || book.Items.Count != taskCount)
            throw new Exception("Plan progress or reminder separation");
        press("撤销完成");
        if (java.Tasks[0].Done != "") throw new Exception("Undo journal task");
        press("标为完成");
        Shot("journal-tasks");
        press("手记");
        press("前一天");
        note().Text = "弄清楚了接口和实现类的区别，试着给书架加了排序。";
        press("前一天");
        note().Text = "写好了 Book 类，给每本书加上书名、作者和阅读状态。";
        press("回到今天");
        Shot("journal");
        var field = note();
        field.Text += "\r\n明天试试按作者搜索。";
        var frame = new DispatcherFrame();
        var wait = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
        wait.Tick += delegate { wait.Stop(); frame.Continue = false; };
        wait.Start();
        Dispatcher.PushFrame(frame);
        if (noteDirty || !File.ReadAllText(testFile).Contains("按作者搜索"))
            throw new Exception("Autosave did not persist");
        Tick(today.AddHours(12));
        Tick(today.AddDays(1));
        if (field != note() || notePicker.Tag.ToString().Contains("今天") || journalDay != today)
            throw new Exception("Midnight moved the entry");
        Tick(today.AddHours(12));
        Console.WriteLine("PASS delayed journal autosave and midnight while writing");
        press(yesterday);
        if (!note().Text.StartsWith("弄清楚")) throw new Exception("Journal history");
        note().Text = "练习了接口和实现类。";
        notePicker.IsDropDownOpen = true;
        Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate {}));
        if (!notePicker.IsDropDownOpen) throw new Exception("Journal date popup");
        notePicker.SelectedDate = today;
        notePicker.IsDropDownOpen = false;
        Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate {}));
        UpdateLayout();
        if (journalDay != today || !note().Text.Contains("按作者搜索"))
            throw new Exception("Journal date picker " + journalDay + " picker " + notePicker.SelectedDate + " " + note().Text);
        press("读完《小王子》");
        if (note().Text != "读到小王子和狐狸告别。") throw new Exception("Mixed plans");
        press("学习 Java");
        Width = 800;
        Height = 560;
        Shot("journal-small", 800, 560);
        note().Text += "记一笔。";
        press("清单");
        plans = null;
        press("手记");
        if (plan.Notes.Count != 3 || plan.Notes[yesterday] != "练习了接口和实现类。" ||
            !note().Text.EndsWith("记一笔。") || plan.CountText() != "1/3" ||
            File.ReadAllText(file).Contains("小王子"))
            throw new Exception("Journal persistence");
        Console.WriteLine("PASS journal creation, backfill, calendar, per-day edits, restart and task isolation");
        CheckNoteRemoval(press, note, today);
        PlanName(plan);
        journalTool.Text = "Java 笔记";
        press("保存名称");
        press("任务  1/3");
        journalTool.Text = "待添加";
        press("标为完成");
        if (journalTool.Text != "待添加")
            throw new Exception("Task draft dropped on toggle");
        press("撤销完成");
        CloseJournalTool();
        press("用 HashMap 做索引");
        journalTool.Text = "学习 Map";
        press("保存计划任务");
        if (plan.Title != "Java 笔记" || plan.Tasks[1].Title != "学习 Map")
            throw new Exception("Plan rename or editing task");
        press("删除计划任务");
        press("确认删除");
        if (plan.Tasks.Count != 2) throw new Exception("Plan task deletion");
        RemovePlan(plan);
        press("取消删除");
        if (plans.Count != 2) throw new Exception("Plan cancel");
        RemovePlan(plan);
        press("确认删除");
        if (plans.Count != 1 || !note().Text.Contains("狐狸")) throw new Exception("Plan deletion");
        press("清单");
        Console.WriteLine("PASS plan task completion, undo, rename, delete and preserving other plans");
    }
    void CheckNoteRemoval(Action<string> press, Func<TextBox> note, DateTime today)
    {
        string key = Entry.Day(today), yesterday = Entry.Day(today.AddDays(-1));
        Func<string, Button> link = day => Nodes<Button>(journalHost)
            .Single(b => AutomationProperties.GetName(b) == day);
        Action<ContextMenu> remove = menu => menu.Items.OfType<MenuItem>()
            .Single(b => AutomationProperties.GetName(b) == "删除这篇手记")
            .RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        var active = note();
        var actions = active.ContextMenu;
        actions.PlacementTarget = active;
        actions.IsOpen = true;
        Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate {}));
        File.WriteAllBytes("work/note-menu.png", Render(actions, (int)actions.ActualWidth, (int)actions.ActualHeight));
        actions.IsOpen = false;
        if (!actions.Items.OfType<MenuItem>().Any(x => x.Command == ApplicationCommands.Copy))
            throw new Exception("Note menu lost editing controls");
        remove(link(yesterday).ContextMenu);
        Shot("note-remove", 800, 560);
        if (!Nodes<TextBlock>(modal).Any(t => t.Text.Contains(plan.Title) &&
                 t.Text.Contains(today.AddDays(-1).ToString("yyyy年M月d日", zh))))
            throw new Exception("Wrong deletion target");
        press("取消删除");
        if (!plan.Notes.ContainsKey(yesterday)) throw new Exception("Cancelled note removal");
        active.Text += "未保存的内容";
        active.CaretIndex = 3;
        remove(link(yesterday).ContextMenu);
        press("确认删除");
        if (plan.Notes.ContainsKey(yesterday) || note() != active || active.CaretIndex != 3 ||
            !active.Text.EndsWith("未保存的内容") || planCount.Text != "2 篇手记")
            throw new Exception("Deleting history affected the open entry");
        active.Text += "新的修改";
        remove(active.ContextMenu);
        press("确认删除");
        if (note().Text != "" || plan.Notes.ContainsKey(key) || noteDirty ||
            planCount.Text != "1 篇手记" || plan.Tasks[0].Done != key || plan.CountText() != "1/3")
            throw new Exception("Deleting current entry changed tasks or autosave state");
        press("前一天");
        if (link(key).ContextMenu != null) throw new Exception("Offered to delete a task-only date");
        note().Text = "补写";
        var card = Nodes<Border>(journalHost).First(b => b.ContextMenu != null);
        remove(card.ContextMenu);
        press("确认删除");
        press("清单");
        plans = null;
        press("手记");
        if (plan.Notes.Count != 1 || !plan.Notes.ContainsKey(Entry.Day(today.AddDays(-2))) ||
            plan.Tasks[0].Done != key || !plans[1].Notes.ContainsKey(key))
            throw new Exception("Single note removal did not persist independently");
        Console.WriteLine("PASS single note menu, cancel, autosave, other dates, plan isolation and completed tasks");
    }
    void FavoriteTest()
    {
        Width = 960;
        Height = 704;
        UpdateLayout();
        if (WebAddress("example.org/a") != "https://example.org/a" ||
            WebAddress("file:///C:/example") != null || WebAddress("javascript:alert(1)") != null ||
            WebAddress("https://user:pw@example.org") != null || WebAddress("C:\\demo.exe") != null)
            throw new Exception("Unexpected URL handler");
        SaveFavorites(new List<Favorite>());
        Favorites();
        Func<string,TextBox> field = name =>
        {
            UpdateLayout();
            return Nodes<TextBox>(modal).Single(x => AutomationProperties.GetName(x) == name);
        };
        Action<string> click = name =>
        {
            UpdateLayout();
            Nodes<Button>(modal).First(x => AutomationProperties.GetName(x) == name)
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            UpdateLayout();
        };
        field("网址").Text = "docs.oracle.com/javase/";
        click("保存收藏");
        click("添加收藏");
        field("名称").Text = "学习平台";
        field("账号").Text = "student@example.org";
        Nodes<PasswordBox>(modal).Single().Password = "fictional-only";
        Shot("favorite-edit");
        var eye = Nodes<Button>(modal).Single(b => AutomationProperties.GetName(b) == "按住查看密码");
        eye.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left)
                       { RoutedEvent = PreviewMouseLeftButtonDownEvent });
        if (!Nodes<TextBlock>(modal).Any(t => t.Text == "fictional-only"))
            throw new Exception("Reveal while holding");
        eye.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left)
                       { RoutedEvent = PreviewMouseLeftButtonUpEvent });
        if (Nodes<TextBlock>(modal).Any(t => t.Text == "fictional-only"))
            throw new Exception("Remask on release");
        click("保存收藏");
        click("添加收藏");
        field("网址").Text = "https://github.com";
        field("名称").Text = "GitHub";
        click("保存收藏");
        Dismiss();
        Favorites();
        Shot("favorites");
        if (Nodes<TextBlock>(modal).Any(t => t.Text.Contains("fictional-only")) ||
            !File.ReadAllText(FavoriteFile).Contains("fictional-only") ||
            File.ReadAllText(file).Contains("fictional-only") || File.ReadAllText(JournalFile).Contains("fictional-only"))
            throw new Exception("Favorite data leaked");
        field("搜索收藏").Text = "student";
        click("编辑收藏");
        if (Nodes<PasswordBox>(modal).Single().Password != "fictional-only")
            throw new Exception("Wrong favorite");
        field("名称").Text = "测试";
        click("保存收藏");
        field("搜索收藏").Text = "测试";
        click("编辑收藏");
        click("删除收藏");
        if (!File.ReadAllText(FavoriteFile).Contains("fictional-only")) throw new Exception("Deleted without confirmation");
        click("删除收藏");
        if (File.ReadAllText(FavoriteFile).Contains("fictional-only") || File.Exists(FavoriteFile + ".bak"))
            throw new Exception("Deleted password still stored");
        Dismiss();
        var data = PasswordData("example");
        if (data.GetText() != "example" || !data.GetDataPresent("CanIncludeInClipboardHistory") ||
            !data.GetDataPresent("CanUploadToCloudClipboard"))
            throw new Exception("Clipboard flags");
        Console.WriteLine("PASS favorite URL, local storage, masking, search, edit, delete and clipboard formats");
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    static extern int WindowStyleBits(IntPtr handle, int index);
    void CheckDeskPin(FrameworkElement surface)
    {
        Action<bool> verify = expected =>
        {
            desktop.UpdateLayout();
            CheckDesktop();
            var handle = new System.Windows.Interop.WindowInteropHelper(desktop).Handle;
            bool nativePin = (WindowStyleBits(handle, -20 /* GWL_EXSTYLE */) & 8 /* WS_EX_TOPMOST */) != 0;
            if (nativePin != expected || desktop.Topmost != expected || Topmost ||
                AutomationProperties.GetName(deskPin) != (expected ? "取消置顶" : "置顶桌面清单") ||
                Notebook.Json().Deserialize<DeskOptions>(File.ReadAllText(DeskFile)).Pinned != expected)
                throw new Exception("Desktop pin state mismatch, expected " + expected);
        };
        verify(false);
        deskPin.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        verify(true);
        File.WriteAllBytes("work/desktop-pinned.png", Render(surface, (int)desktop.ActualWidth, (int)desktop.ActualHeight));
        ToggleDesktop();
        ToggleDesktop();
        verify(true);
        desktop.Hide();
        desktop.Topmost = false;
        deskOptions = new DeskOptions();
        StartDesktop();
        verify(true);
        deskPin.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        verify(false);
        Console.WriteLine("PASS desktop pin, native topmost, hide/show, restart settings, unpin and main window isolation");
    }
    void DesktopTest()
    {
        if (InsideWorkArea(new Rect(-1280, 0, 1280, 720), new Point(-220, 580), 320, 450) != new Point(-320, 270))
            throw new Exception("Desktop should stay within monitor work area");
        DateTime now = DateTime.Now;
        book.Items.Clear();
        var t = new Entry { Title = "整理读书笔记", Daily = true, Start = Entry.Day(now), Minute = 510 };
        book.Items.Add(t);
        book.Items.Add(new Entry { Title = "下班取快递", Start = Entry.Day(now), Minute = 1110 });
        book.Items.Add(new Entry { Title = "未来任务", Start = Entry.Day(now.AddDays(1)) });
        var java = new JournalPlan { Title = "学习 Java" };
        java.Tasks.Add(new PlanTask { Title = "复习集合", Done = Entry.Day(now) });
        java.Tasks.Add(new PlanTask { Title = "写一个图书管理小程序" });
        java.Tasks.Add(new PlanTask { Title = "用 HashMap 做索引" });
        plans.Insert(0, java);
        plans.Last().Tasks.Add(new PlanTask { Title = "读到第十章" });
        plan = java;
        Go(JournalPage);
        var area = SystemParameters.WorkArea;
        Notebook.WriteLocal(DeskFile, new DeskOptions { Visible = false, X = area.Left + 24, Y = area.Top + 20 });
        StartDesktop();
        if (desktop != null) throw new Exception("Desktop hidden preference");
        ToggleDesktop();
        RefreshDesk(now);
        desktop.UpdateLayout();
        if (Math.Abs(desktop.Left - area.Left - 24) > 2 || Math.Abs(desktop.Top - area.Top - 20) > 2)
            throw new Exception("Saved desktop position not restored");
        Console.WriteLine("PASS desktop startup, visibility preference, monitor bounds and saved position");
        var surface = (FrameworkElement)desktop.Content;
        File.WriteAllBytes("work/desktop.png", Render(surface, (int)desktop.ActualWidth, (int)desktop.ActualHeight));
        CheckDeskPin(surface);
        Func<string, bool> visible = name => Nodes<TextBlock>(surface).Any(n => n.Text == name);
        Action<string> check = name =>
        {
            desktop.UpdateLayout();
            Nodes<Button>(surface).Single(b => AutomationProperties.GetName(b) == "完成 " + name)
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            desktop.UpdateLayout();
        };
        if (desktop.Topmost || desktop.ShowInTaskbar || desktop.Owner != null || visible("未来任务") ||
            visible("复习集合") || !visible(t.Title) || !visible("读到第十章"))
            throw new Exception("Desktop filtering");
        UpdateLayout();
        var note = Nodes<TextBox>(journalHost).Single(b => AutomationProperties.GetName(b) == "每日手记");
        note.Text = "正在写的内容";
        note.CaretIndex = 3;
        check(t.Title);
        if (!Notebook.Load(file).Items[0].Finished(now) || !note.IsVisible || note.CaretIndex != 3)
            throw new Exception("Desktop toggling task");
        check("写一个图书管理小程序");
        if (java.Tasks[1].Done != Entry.Day(now) || visible("写一个图书管理小程序") ||
            note.CaretIndex != 3 || note.Text != "正在写的内容" || !note.IsVisible)
            throw new Exception("Desktop toggling plan");
        CheckPlanHistory(now, java, check);
        Go(0);
        Toggle(t);
        desktop.UpdateLayout();
        if (!Nodes<Button>(surface).Any(b => AutomationProperties.GetName(b) == "完成 " + t.Title))
            throw new Exception("Main to desktop sync");
        SaveDeskPosition();
        if (!File.Exists(DeskFile)) throw new Exception("Desktop settings");
        Hide();
        if (!desktop.IsVisible) throw new Exception("Widget hidden with main");
        Show();
        ToggleDesktop();
        if (desktop.IsVisible || Notebook.Json().Deserialize<DeskOptions>(File.ReadAllText(DeskFile)).Visible)
            throw new Exception("Widget hide");
        Console.WriteLine("PASS desktop filter, both sync directions, tray, position, hide and journal caret");
    }
    void CheckPlanHistory(DateTime now, JournalPlan java, Action<string> deskCheck)
    {
        var order = menu.Children.OfType<Button>().Select(b => AutomationProperties.GetName(b));
        if (String.Join(" ", order) != "清单 每日 日历 手记 完成")
            throw new Exception("Bottom navigation order");
        Action<FrameworkElement, string> press = (area, name) =>
        {
            UpdateLayout();
            Nodes<Button>(area).First(b => AutomationProperties.GetName(b) == name)
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            UpdateLayout();
        };
        press(menu, "日历");
        if (page != 2) throw new Exception("Calendar navigation");
        press(menu, "完成");
        if (page != 3 || !progress.Text.Contains("3 条")) throw new Exception("Completion navigation");
        string title = java.Tasks[2].Title;
        deskCheck(title);
        UpdateLayout();
        if (!progress.Text.Contains("4 条") || Nodes<TextBlock>(rows).Count(b => b.Text == title) != 1)
            throw new Exception("Live plan history");
        press(pageRail, "按年查看");
        if (!progress.Text.Contains("4 条")) throw new Exception("Year with plan tasks");
        press(pageRail, now.ToString("M月") + "完成 4 项");
        press(pageRail, now.ToString("M月d日") + "完成 4 项");
        if (historyDay != now.Date || rows.Children.OfType<Grid>().Count(g => g.ContextMenu != null) != 4)
            throw new Exception("Drill into plan completions");
        press(rows, "返回全月");
        var row = rows.Children.OfType<Grid>().Single(g => Nodes<TextBlock>(g).Any(n => n.Text == title));
        press(row, "撤销完成");
        desktop.UpdateLayout();
        if (!progress.Text.Contains("3 条") || java.Tasks[2].Done != "" ||
            !Nodes<TextBlock>(deskItems).Any(b => b.Text == title))
            throw new Exception("Undo from completed list");
        press(rows, "查看当天手记");
        if (page != JournalPage || plan != java || journalDay != now.Date ||
            !plan.Notes[Entry.Day(now)].Contains("正在写的内容"))
            throw new Exception("History linked to wrong note");
        press(menu, "完成");
        if (Completions().Count() != 3 || book.Items.Count != 3)
            throw new Exception("Plan completions duplicated or scheduled");
        Console.WriteLine("PASS nav order, merged completions, monthly/yearly totals, chart drill, live desktop and undo");
    }
    void SelectClock(string label, int hour, int minute, bool capture = false)
    {
        ClickEditor(label);
        Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate {}));
        var popup = clockPopup;
        if (popup == null || !popup.IsOpen)
            throw new Exception("Clock did not open: " + label);
        var view = (FrameworkElement)popup.Child;
        Action<int, string, int> select = (n, unit, count) =>
        {
            view.UpdateLayout();
            var grid = Nodes<UniformGrid>(view).Single();
            if (grid.Children.Count != count || Nodes<TextBox>(view).Any())
                throw new Exception("Time choices missing");
            if (capture)
                File.WriteAllBytes("work/clock-" + count + ".png", Render(view, (int)view.ActualWidth, (int)view.ActualHeight));
            var button = Nodes<Button>(grid).Single(b => AutomationProperties.GetName(b) == n.ToString("00") + unit);
            if (button.ActualWidth < 28 || button.ActualHeight < 28)
                throw new Exception("Clock target too small");
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        };
        select(hour, "时", 24);
        select(minute, "分", 60);
        if (popup.IsOpen)
            throw new Exception("Clock still open");
    }
    void CheckFixedEditor()
    {
        var alarm = DateTime.Today.AddHours(17).AddMinutes(30);
        Width = 800;
        Height = 560;
        selected = alarm.Date;
        Go(0);
        draft.Text = "下班前整理今日笔记";
        ClickEditor("设置提醒");
        Func<string,TextBox> part = label => Nodes<TextBox>(editorHost)
            .Single(b => AutomationProperties.GetName(b) == label);
        SelectClock("开始时间", 18, 0);
        part("开始时间分钟").Text = "23";
        if (readBuffer().Time != "18:23")
            throw new Exception("Start minute overwrote the hour");
        part("开始时间分钟").Text = "00";
        ClickEditor("每天定点");
        var hh = part("提醒时间小时");
        var mm = part("提醒时间分钟");
        hh.Clear();
        mm.Clear();
        UpdateLayout();
        if (hh.MaxLength != 2 || mm.MaxLength != 2 || readBuffer().AlarmTime != ":" ||
            !Nodes<TextBlock>(editorHost).Any(b => b.Text == ":" && b.IsVisible))
            throw new Exception("Clock separator removed while editing");
        hh.Text = "24";
        mm.Text = "00";
        ClickEditor("添加任务");
        if (book.Items.Any()) throw new Exception("Hour 24 accepted");
        hh.Text = "17";
        mm.Text = "60";
        ClickEditor("添加任务");
        if (book.Items.Any()) throw new Exception("Minute 60 accepted");
        mm.Text = "30";
        hh.Text = "09";
        if (readBuffer().AlarmTime != "09:30" || readBuffer().Time != "18:00")
            throw new Exception("Hour overwrote minutes or start time");
        hh.Text = "17";
        mm.Clear();
        FoldEditor();
        ClickEditor("继续草稿");
        if (readBuffer().AlarmTime != "17:") throw new Exception("Partial minute draft lost");
        part("提醒时间分钟").Text = "30";
        if (readBuffer().AlarmTime != "17:30") throw new Exception("Minute changed the hour");
        Console.WriteLine("PASS split clock, permanent colon, range limits, separate edits and incomplete draft recovery");
        SelectClock("提醒时间", 23, 59);
        if (readBuffer().AlarmTime != "23:59" || readBuffer().Time != "18:00")
            throw new Exception("Alarm changed the start time");
        SelectClock("提醒时间", 0, 0);
        if (readBuffer().AlarmTime != "00:00")
            throw new Exception("Midnight selection lost");
        SelectClock("提醒时间", 17, 30, true);
        ClickEditor("提醒时间");
        var panel = clockPopup.Child;
        Nodes<Button>(panel).Single(b => AutomationProperties.GetName(b) == "08时")
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        clockPopup.IsOpen = false;
        if (readBuffer().AlarmTime != "17:30")
            throw new Exception("Dismissed hour change leaked into task");
        ClickEditor("1 小时");
        if (readBuffer().Time != "18:00")
            throw new Exception("Lost start time");
        ClickEditor("每天定点");
        FoldEditor();
        ClickEditor("继续草稿");
        if (readBuffer().Time != "18:00" || readBuffer().AlarmTime != "17:30" ||
            !book.Pending.Daily || book.Pending.Mode != 4)
            throw new Exception("Lost fixed schedule draft");
        ClickEditor("添加任务");
        var fixedTask = book.Items.Single();
        if (!fixedTask.FixedDaily || !fixedTask.Remind || !fixedTask.Daily || fixedTask.Minute != 1080 ||
            fixedTask.AlarmMinute != 1050 || Slot(fixedTask) != 2)
            throw new Exception("Fixed mode did not save");
        var hourly = new Entry { Title = "整理项目资料", Start = fixedTask.Start, Minute = 16 * 60 + 30 };
        book.Items.Add(hourly);
        var preview = alarm.AddMinutes(-35);
        Draw(preview);
        Edit(fixedTask, true, preview);
        Shot("fixed-small", 800, 560);
        foreach (var name in new[] { "每天", "提醒时间" })
        {
            var button = Nodes<Button>(editorHost).Single(b => AutomationProperties.GetName(b) == name);
            if (button.TranslatePoint(new Point(button.ActualWidth, 0), editorHost).X > editorHost.ActualWidth - 8)
                throw new Exception("Cropped control: " + name);
        }
        if (!Nodes<TextBlock>(editorHost).Any(b => b.Text.Contains("17:30") && b.Text.Contains("每天一次")) ||
            !Nodes<TextBlock>(editorHost).Any(b => b.IsVisible && b.Text == "全天") ||
            Nodes<Button>(editorHost).Any(b => b.IsVisible && AutomationProperties.GetName(b) == "开始时间"))
            throw new Exception("Wrong fixed reminder preview");
        ClickEditor("自定义");
        var minutes = Nodes<TextBox>(editorHost).Single(b => AutomationProperties.GetName(b) == "自定义提醒分钟数");
        if (minutes.TranslatePoint(new Point(minutes.ActualWidth, 0), editorHost).X + 35 > editorHost.ActualWidth)
            throw new Exception("Custom minutes do not fit");
        ClickEditor("每天定点");
        Width = 960;
        Height = 704;
        Shot("fixed", 960, 704);
        ClickEditor("保存任务");
        Tick(alarm.AddSeconds(-1));
        Tick(alarm.AddSeconds(2));
        var restored = Notebook.Load(file).Items;
        if (restored[0].Minute != 1080 || restored[0].AlarmMinute != 1050 ||
            !restored[0].FixedDaily || restored[0].Last != Entry.Key(alarm) ||
            restored[0].Due(alarm.AddSeconds(15)) != null || restored[1].Last != Entry.Key(alarm) ||
            restored[1].Due(alarm.AddHours(1)) == null || restored[0].Due(alarm.AddHours(1)) != null)
            throw new Exception("Mixed reminders on restart");
        Edit(book.Items[0]);
        ClickEditor("30 分钟");
        ClickEditor("保存任务");
        if (book.Items[0].FixedDaily || book.Items[0].Due(alarm.AddMinutes(30)) != null ||
            book.Items[0].Due(alarm.AddMinutes(60)) != alarm.AddMinutes(60))
            throw new Exception("Switch back to interval");
        Console.WriteLine("PASS clock buttons, all 24 hours and 60 minutes, independent times through mode changes");
        book.Items.Clear();
        var completed = restored[0];
        book.Items.Add(completed);
        var tomorrow = alarm.AddDays(1);
        completed.Toggle(tomorrow.Date.AddHours(8));
        book.Save(file);
        book.Items = Notebook.Load(file).Items;
        Tick(tomorrow);
        if (!book.Items.Single().Finished(tomorrow) || book.Items.Single().Last != Entry.Key(alarm))
            throw new Exception("Completed task notified after restart");
        Tick(tomorrow.AddDays(1));
        if (book.Items.Single().Last != Entry.Key(tomorrow.AddDays(1)))
            throw new Exception("Early completion suppressed the following day");
        book.Items.Clear();
        Console.WriteLine("PASS completed at 08:00, no 17:30 dispatch after restart, dispatch resumes the next day");
        Console.WriteLine("PASS fixed draft, compact editor, preview, restart, mixed daily and interval reminders");
    }
    public static void VisualTest(string path)
    {
        Styles();
        var icon = new Image { Source = Logo() };
        var png = Render(icon, 128, 128);
        using (var f = new BinaryWriter(File.Create("work/app.ico")))
        {
            f.Write(new byte[] { 0, 0, 1, 0, 1, 0, 128, 128, 0, 0, 1, 0, 32, 0 });
            f.Write(png.Length);
            f.Write(22);
            f.Write(png);
        }
        var book = new Notebook();
        var w = new Main(book, path);
        w.Width = 960;
        w.Height = 704;
        w.ShowActivated = false;
        w.ShowInTaskbar = false;
        w.Left = -5000;
        w.Top = -5000;
        w.WindowStartupLocation = WindowStartupLocation.Manual;
        w.Show();
        w.UpdateLayout();
        w.Shot("empty");
        w.CheckHint(w.draft);
        w.ClickEditor("备注");
        w.CheckHint(Nodes<TextBox>(w.editorHost).Single(b => AutomationProperties.GetName(b) == "备注"));
        w.ResetEditor();
        var d = new DateTime(2026, 4, 15, 9, 25, 0);
        Action<string, int, bool, string> add = (name, hour, daily, note) => book.Items.Add(
            new Entry { Title = name, Daily = daily, Start = Entry.Day(d), Minute = hour, Note = note });
        add("整理项目周报", 9 * 60, true, "核对上周数据，补充本周计划");
        add("取快递", 12 * 60 + 30, false, "");
        add("下班后慢跑 3 公里", 18 * 60, true, "");
        add("给绿萝浇水", 8 * 60, false, "");
        book.Items.Last().Toggle(d);
        book.Items[0].IntervalMinutes = 30;
        book.Items[1].IntervalMinutes = 45;
        w.selected = d.Date;
        w.Draw(d);
        w.Shot("preview");
        w.CheckTargets();
        w.CheckActions();
        w.Edit(book.Items.First(), true, d);
        w.Shot("edit");
        w.Edit(book.Items[1], true, d);
        w.Shot("interval");
        w.CheckPopup();
        w.ResetEditor();
        w.Settings();
        w.Shot("wechat");
        w.Dismiss();
        var saved = book.Items;
        book.Items = new List<Entry>();
        add("晨间拉伸", 7 * 60 + 15, true, "十分钟就好");
        add("整理工作清单", 9 * 60, true, "先挑三件最重要的事");
        add("午饭后散步", 12 * 60 + 30, true, "");
        add("读书半小时", 20 * 60, true, "");
        add("写日记", 22 * 60, true, "");
        for (int i = 0; i < book.Items.Count; i++)
        {
            Entry item = book.Items[i];
            item.Start = Entry.Day(d.Date.AddDays(-26 + i * 4));
            for (int k = 1; k <= 26 - i * 4; k++)
                if ((i + 2 + k * 7) % 5 != 0 && (i + k) % 4 != 0)
                    item.Done.Add(Entry.Day(d.AddDays(-k)));
        }
        book.Items[0].Done.Add(Entry.Day(d));
        book.Items[1].Done.Add(Entry.Day(d));
        book.Items[2].Done.Add(Entry.Day(d));
        add("预约周末的羽毛球场", 10 * 60, false, "");
        book.Items.Last().Toggle(d);
        w.page = 1;
        w.ResetEditor();
        w.Draw(d.Date.AddHours(22).AddMinutes(25));
        w.Shot("daily");
        w.CheckTargets();
        w.ChangeGroup(2, d);
        if (w.rows.Children.Count != 1)
            throw new Exception("daily filtering");
        w.ChangeGroup(-1, d);
        if (w.rows.Children.Count != 5)
            throw new Exception("daily reset");
        Console.WriteLine("PASS time groups and reset");
        add("取快递", 16 * 60, false, "南门驿站");
        book.Items.Last().Start = Entry.Day(d.AddDays(1));
        w.selected = d.Date.AddDays(1);
        w.page = 2;
        w.ResetEditor();
        w.Draw(d);
        w.Shot("plan");
        w.CheckTargets();
        if (w.rows.Children.Count != 6 || w.draftDay.SelectedDate != w.selected)
            throw new Exception("plan day");
        w.draft.Text = "日期测试";
        w.PickDay(new DateTime(2028, 2, 29));
        if (w.draftDay.SelectedDate != new DateTime(2028, 2, 29))
            throw new Exception("leap day");
        if (w.draft.Text != "日期测试")
            throw new Exception("draft preservation");
        w.PickDay(DateTime.Today.AddDays(6));
        w.draft.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(w.draft), 0,
                                            Key.Enter) { RoutedEvent = Keyboard.KeyDownEvent });
        if (w.page != 2 || book.Items.Last().Since() != DateTime.Today.AddDays(6) || w.draft.Text != "")
            throw new Exception("plan input");
        book.Items.RemoveAt(book.Items.Count - 1);
        Console.WriteLine("PASS calendar selection, daily occurrences, leap day and adding to selected date");
        var study = new JournalPlan { Title = "学习 Java" };
        study.Tasks.Add(new PlanTask { Title = "用 HashMap 做索引", Done = Entry.Day(d) });
        study.Tasks.Add(new PlanTask { Title = "写一个图书管理小程序", Done = Entry.Day(d.AddDays(-1)) });
        study.Tasks.Add(new PlanTask { Title = "学习接口", Done = Entry.Day(d.AddMonths(-1)) });
        study.Tasks.Add(new PlanTask { Title = "下个练习" });
        study.Notes[Entry.Day(d)] = "正文不计入任务";
        Notebook.WriteLocal(w.JournalFile, new List<JournalPlan> { study });
        w.plans = null;
        w.page = 3;
        w.period = d.Date;
        w.ResetEditor();
        w.Draw(d);
        w.Shot("history");
        if (w.Completions().Count(x => x.Step != null) != 3 ||
            Nodes<TextBlock>(w.rows).Count(b => b.Text == study.Title) != 2)
            throw new Exception("Pre-existing journal completions or month filtering");
        w.CheckTargets();
        int monthRows = w.rows.Children.Count;
        w.SetPeriod(d, true);
        if (w.rows.Children.Count <= monthRows)
            throw new Exception("annual history");
        w.Shot("year");
        w.SetPeriod(d.AddYears(-1), true);
        if (!w.progress.Text.Contains("0 条"))
            throw new Exception("history filtering");
        Console.WriteLine("PASS monthly and annual history, no data");
        w.annual = false;
        w.period = d.Date;
        w.selected = d.Date.AddDays(1);
        w.Width = 800;
        w.Height = 560;
        foreach (int i in new[] { 1, 2, 3 })
        {
            w.page = i;
            w.ResetEditor();
            w.Draw(i == 1 ? d.Date.AddHours(22).AddMinutes(25) : d);
            w.Shot("compact" + i, 800, 560);
        }
        book.Items = saved;
        w.selected = d.Date;
        w.page = 0;
        w.ResetEditor();
        w.Draw(d);
        w.Width = 800;
        w.Height = 560;
        w.Shot("small", 800, 560);
        w.Edit(book.Items[1], true, d);
        w.Shot("small-edit", 800, 560);
        w.Dismiss();
        w.selected = DateTime.Today;
        w.Go(0);
        w.draft.Text = "回车新增";
        var source = PresentationSource.FromVisual(w.draft);
        w.draft.RaiseEvent(new System.Windows.Input.KeyEventArgs(
            System.Windows.Input.Keyboard.PrimaryDevice, source, 0,
            System.Windows.Input.Key.Enter) { RoutedEvent = Keyboard.KeyDownEvent });
        if (book.Items.Last().Title != "回车新增" || w.draft.Text != "")
            throw new Exception("inline add");
        w.Toggle(book.Items.Last());
        if (!Notebook.Load(path).Items.Last().Finished(DateTime.Now))
            throw new Exception("complete");
        Console.WriteLine("PASS inline editor and saved completion");
        w.Go(0);
        w.draft.Text = "间隔设置";
        w.ClickEditor("设置提醒");
        w.ClickEditor("30 分钟");
        w.ClickEditor("添加任务");
        if (Notebook.Load(path).Items.Last().IntervalMinutes != 30)
            throw new Exception("half hour preset");
        w.Edit(book.Items.Last());
        w.ClickEditor("自定义");
        var custom =
            Nodes<TextBox>(w.editorHost).First(b => AutomationProperties.GetName(b) == "自定义提醒分钟数");
        custom.Text = "0";
        w.ClickEditor("保存任务");
        if (w.editing == null || Notebook.Load(path).Items.Last().IntervalMinutes != 30)
            throw new Exception("zero accepted");
        custom.Text = "37";
        w.ClickEditor("保存任务");
        if (Notebook.Load(path).Items.Last().IntervalMinutes != 37)
            throw new Exception("persisted interval");
        w.Edit(book.Items.Last());
        w.ClickEditor("关闭");
        w.ClickEditor("保存任务");
        if (Notebook.Load(path).Items.Last().Remind)
            throw new Exception("off preset");
        w.Edit(book.Items.Last());
        w.ClickEditor("1 小时");
        w.ClickEditor("保存任务");
        if (!book.Items.Last().Remind || book.Items.Last().IntervalMinutes != 60)
            throw new Exception("hour preset");
        Console.WriteLine("PASS actual interval controls, invalid input, saved custom minutes, off and re-enable");
        var before = book.Items.Last();
        w.Edit(before);
        w.draft.Text = "尚未保存的修改";
        w.ClickEditor("30 分钟");
        if (w.HandleBlank(w.draft) || !w.HasOpenEditor())
            throw new Exception("Editor folded inside input");
        var hit = w.rows.Children.OfType<Grid>().First();
        var emptyHit = hit.InputHitTest(new Point(hit.ActualWidth - 135, 20)) as DependencyObject;
        if (!w.HandleBlank(emptyHit) || w.HasOpenEditor() || w.editing != null)
            throw new Exception("Did not fold on blank space");
        var disk = Notebook.Load(path);
        var original = disk.Items.Last();
        if (original.Title != "间隔设置" || original.IntervalMinutes != 60 || original.Pending == null ||
            original.Pending.Title != "尚未保存的修改" || original.Pending.Mode != 1)
            throw new Exception("Draft changed a scheduled task");
        w.Go(1);
        w.Go(0);
        if (w.HasOpenEditor())
            throw new Exception("Draft auto-expanded on tab change");
        w.Edit(before);
        if (w.draft.Text != "尚未保存的修改")
            throw new Exception("Lost draft on navigation");
        w.ClickEditor("保存任务");
        if (book.Items.Last().IntervalMinutes != 30 || book.Items.Last().Pending != null)
            throw new Exception("Saving resumed draft failed");
        w.draft.Text = "准备新建的任务";
        w.ClickEditor("设置提醒");
        w.ClickEditor("自定义");
        Nodes<TextBox>(w.editorHost).First(b => AutomationProperties.GetName(b) == "自定义提醒分钟数").Text = "29";
        int number = book.Items.Count;
        if (!w.HandleBlank(w.sheet) || book.Items.Count != number || Notebook.Load(path).Pending.Custom != "29")
            throw new Exception("New task draft was lost");
        w.ClickEditor("继续草稿");
        if (w.draft.Text != "准备新建的任务")
            throw new Exception("Draft not restored");
        w.ClickEditor("取消编辑");
        if (Notebook.Load(path).Pending != null || book.Items.Count != number)
            throw new Exception("Draft not discarded");
        Console.WriteLine("PASS fold on blank space, preserve active schedule, resume and discard local drafts");
        w.Go(1);
        w.draft.Text = "每日练习";
        w.draft.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(w.draft), 0,
                                            Key.Enter) { RoutedEvent = Keyboard.KeyDownEvent });
        var task = book.Items.Last();
        if (task.Title != "每日练习" || !task.Daily)
            throw new Exception("daily tab");
        w.Edit(task);
        w.draft.Text = "每日练习 15 分钟";
        w.draft.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(w.draft), 0,
                                            Key.Enter) { RoutedEvent = Keyboard.KeyDownEvent });
        if (book.Items.Last().Title != "每日练习 15 分钟")
            throw new Exception("edit");
        Console.WriteLine("PASS daily task and edit");
        w.Flip(1);
        if (w.selected != DateTime.Today.AddDays(1))
            throw new Exception("ruler");
        w.Flip(0);
        if (w.selected != DateTime.Today)
            throw new Exception("back to today");
        Console.WriteLine("PASS date ruler");
        w.CheckDelete();
        book.Items.Clear();
        w.JournalTest();
        w.FavoriteTest();
        w.DesktopTest();
        book.Items.Clear();
        w.CheckFixedEditor();
        var example = new Entry { Title = "测试时钟", Minute = 9 * 60, Start = Entry.Day(d), Daily = true };
        book.Items.Add(example);
        w.Tick(d);
        if (example.Last != "")
            throw new Exception("early scheduler");
        w.Tick(d.AddHours(1));
        var restored = Notebook.Load(path).Items.Single();
        if (restored.Last != Entry.Key(d.Date.AddHours(10)) || restored.Due(d.AddHours(1)) != null)
            throw new Exception("scheduler restart");
        w.Tick(d.AddHours(2));
        if (example.Last != Entry.Key(d.Date.AddHours(11)))
            throw new Exception("second scheduler");
        example.Toggle(d.AddHours(2));
        w.Tick(d.AddHours(3));
        if (example.Last != Entry.Key(d.Date.AddHours(11)))
            throw new Exception("stop");
        Console.WriteLine("PASS persisted reminder schedule, second hour and stop");
        w.InitTray();
        w.Close();
        if (w.IsVisible)
            throw new Exception("Tray");
        w.Restore();
        if (!w.IsVisible)
            throw new Exception("Restore");
        w.tray.Dispose();
        w.exit = true;
        w.Close();
        Console.WriteLine("PASS tray and restore");
    }
}
