using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Automation;
using System.Windows.Threading;

// Plan tasks are never scheduled. A completion date links each result to its journal page.
public class PlanTask
{
    public string Title = "", Done = "";
}
public class JournalPlan
{
    public string Title = "";
    public Dictionary<string, string> Notes = new Dictionary<string, string>();
    public List<PlanTask> Tasks = new List<PlanTask>();
    internal string PendingTask = "";
    internal PlanTask PendingEdit;
    public IEnumerable<string> Days()
    {
        return Notes.Keys.Concat(Tasks.Where(t => t.Done != "").Select(t => t.Done))
            .Distinct().OrderByDescending(k => k, StringComparer.Ordinal);
    }
    public string CountText()
    {
        return Tasks.Count(t => t.Done != "") + "/" + Tasks.Count;
    }
}

partial class Main
{
    List<JournalPlan> plans;
    JournalPlan plan;
    DateTime journalDay = DateTime.Today;
    bool taskMode, noteDirty;
    DatePicker notePicker;
    TextBlock saveState, planCount;
    TextBox journalTool;
    Action cancelTool;
    Action<DateTime> refreshJournalDate;
    Action refreshResults;
    Button journalTasksTab;
    void SyncJournal(JournalPlan changed)
    {
        if (page == 3)
        {
            Draw(DateTime.Now);
            return;
        }
        if (page != JournalPage) return;
        pageRail.Children.Clear();
        DrawShelf();
        if (plan != changed) return;
        if (notePicker != null)
        {
            journalTasksTab.Content = Txt("任务  " + plan.CountText(), 12.5, muted);
            refreshResults();
        }
        else if (taskMode && journalTool != null && AutomationProperties.GetName(journalTool) == "计划任务名称")
            DrawJournal();
    }
    int historySize = 30;
    readonly DispatcherTimer journalTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(650) };
    string JournalFile { get { return Path.ChangeExtension(file, "journal.json"); } }

    bool LoadPlans()
    {
        if (plans != null)
            return true;
        try
        {
            var data = File.Exists(JournalFile)
                ? Notebook.Json().Deserialize<List<JournalPlan>>(File.ReadAllText(JournalFile))
                : new List<JournalPlan>();
            foreach (var p in data)
            {
                if (String.IsNullOrWhiteSpace(p.Title) || p.Tasks.Any(t => String.IsNullOrWhiteSpace(t.Title) ||
                    t.Done == null) || p.Notes.Values.Any(v => v == null))
                    throw new InvalidDataException();
                foreach (string key in p.Days())
                    DateTime.ParseExact(key, "yyyy-MM-dd", CultureInfo.InvariantCulture);
            }
            plans = data;
            plan = plans.FirstOrDefault();
            return true;
        }
        catch
        {
            return false;
        }
    }

    bool WritePlans(bool warn)
    {
        try
        {
            Notebook.WriteLocal(JournalFile, plans);
            return true;
        }
        catch
        {
            if (warn)
                MessageBox.Show(this, "手记未保存。请检查磁盘空间和目录权限后重试。\n" + JournalFile, "晴单");
            return false;
        }
    }

    bool SaveNote(bool warn)
    {
        journalTimer.Stop();
        if (!noteDirty)
            return true;
        noteDirty = !WritePlans(warn);
        saveState.Text = noteDirty ? "未保存，按 Ctrl+S 重试" : "已自动保存";
        saveState.Foreground = C(noteDirty ? red : muted);
        return !noteDirty;
    }

    bool ChangePlans(Action change, Action rollback)
    {
        if (!SaveNote(true))
            return false;
        change();
        if (WritePlans(true))
        {
            RefreshDesk(DateTime.Now);
            return true;
        }
        rollback();
        return false;
    }

    void ShowPlan(JournalPlan target, DateTime day, bool tasks = false)
    {
        if (!SaveNote(true))
            return;
        plan = target;
        journalDay = day.Date;
        taskMode = tasks;
        historySize = 30;
        DrawJournal();
    }

    void CloseJournalTool()
    {
        if (notePicker != null && notePicker.IsDropDownOpen)
            notePicker.IsDropDownOpen = false;
        else if (cancelTool != null)
            cancelTool();
        else
            Keyboard.ClearFocus();
    }

    // Rename and create in the same line, without a separate settings window.
    void StartPlan() { PlanName(null); }
    void PlanName(JournalPlan target)
    {
        if (plans == null || !SaveNote(true))
            return;
        var old = target == null ? "" : target.Title;
        var field = PlainText(old, 60, 16, "计划名称");
        journalHost.Children.Clear();
        notePicker = null;
        refreshJournalDate = null;
        journalTool = field;
        cancelTool = DrawJournal;
        var page = At(journalHost, Stack(), 36, 0, 36);
        page.VerticalAlignment = VerticalAlignment.Center;
        page.MaxWidth = 480;
        At(page, Txt(target == null ? "新建计划" : "修改计划名称", 26, ink, true));
        var box = At(page, Box(white, 15), 0, 22);
        box.Height = 62;
        Shadow(box, 4, 14, .06);
        var form = new Grid();
        box.Child = form;
        var slot = At(form, new Grid(), 17, 0, 104);
        At(slot, field);
        Hint(slot, field, "例如，学习 Java");
        var hint = At(page, Txt("每天一篇手记，也可以在计划里列出小任务。", 13, muted), 2, 14);
        Action submit = delegate
        {
            string name = field.Text.Trim();
            if (name.Length == 0 || plans.Any(p => p != target && p.Title == name))
            {
                hint.Text = name.Length == 0 ? "写下计划名称。" : "已有同名计划，换个名字试试。";
                hint.Foreground = C(red);
                field.Focus();
                return;
            }
            if (target == null)
            {
                var created = new JournalPlan { Title = name };
                if (ChangePlans(() => plans.Insert(0, created), () => plans.Remove(created)))
                    ShowPlan(created, DateTime.Today);
            }
            else if (ChangePlans(() => target.Title = name, () => target.Title = old))
                DrawJournal();
        };
        var buttons = At(form, Stack(true), 0, 0, 11);
        Right(buttons);
        if (plans.Count > 0)
            At(buttons, Btn(I("close", muted, 18), DrawJournal, "Transparent", 30, 36, "取消修改计划"));
        At(buttons, Btn(Txt(target == null ? "创建" : "保存", 14, white, true), submit, Accent, 60, 36,
                        target == null ? "创建计划" : "保存名称"), 4);
        field.KeyDown += delegate(object o, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) { e.Handled = true; submit(); }
        };
        field.Focus();
        field.SelectAll();
    }

    void RemovePlan(JournalPlan target)
    {
        int index = plans.IndexOf(target);
        ConfirmRemoval("删除计划？", target.Title,
            "将一并删除 " + target.Notes.Count + " 篇手记和 " + target.Tasks.Count + " 项任务。此操作无法撤销。",
            () => ChangePlans(() => plans.RemoveAt(index), () => plans.Insert(index, target)), delegate
            {
                if (plan == target)
                    ShowPlan(plans.FirstOrDefault(), DateTime.Today);
                else
                    DrawJournal();
            });
    }

    static ScrollViewer JournalScroll()
    {
        return new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                                  HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
    }

    void DrawJournal()
    {
        pageRail.Children.Clear();
        journalHost.Children.Clear();
        journalTool = null;
        cancelTool = null;
        refreshJournalDate = null;
        notePicker = null;
        if (!LoadPlans())
        {
            Center(At(journalHost, Txt("无法读取手记，已保留原文件。", 16, red)));
            return;
        }
        DrawShelf();
        if (plan == null)
        {
            StartPlan();
            return;
        }
        var top = At(journalHost, new Grid { Height = 50 }, 29, 39, 29);
        top.VerticalAlignment = VerticalAlignment.Top;
        var title = At(top, Txt(plan.Title, 26, ink, true), 0, 0, 182);
        title.ToolTip = plan.Title;
        top.ContextMenu = PlanMenu(plan);
        var switcher = At(top, Box("#BEFFFFFF", 20));
        Right(switcher);
        switcher.Padding = new Thickness(4);
        var tabs = Stack(true);
        switcher.Child = tabs;
        At(tabs, Option("手记", !taskMode, 62, () => ShowPlan(plan, DateTime.Today)));
        journalTasksTab = At(tabs, Option("任务  " + plan.CountText(), taskMode, 93, () => ShowPlan(plan, journalDay, true)));
        var content = At(journalHost, JournalScroll(), 19, 95, 9);
        var paper = Stack();
        content.Content = paper;
        if (taskMode)
            PlanTasks(paper);
        else
            WritePage(paper);
    }

    ContextMenu PlanMenu(JournalPlan target)
    {
        return EditMenu(() => PlanName(target), () => RemovePlan(target), () => plans.Contains(target));
    }

    void DrawShelf()
    {
        Light(pageRail, -110, -120, 460, 390, "#32479778");
        var top = At(pageRail, new Grid { Height = 50 }, 26, 39, 25);
        top.VerticalAlignment = VerticalAlignment.Top;
        At(top, Txt("我的计划", 28, white, true));
        Right(At(top, Glass("add", StartPlan, "新建计划")));
        var scroll = At(pageRail, JournalScroll(), 12, 105, 6, 18);
        var shelf = Stack();
        scroll.Content = shelf;
        if (plans.Count == 0)
        {
            var art = At(shelf, new Grid { Width = 205, Height = 216 }, 0, 58, 8);
            for (int i = 2; i >= 0; i--)
            {
                var cover = At(art, Box(new[] { "#FFF0CE", "#F2BA95", "#ABC9CA" }[i], 12));
                cover.Width = 138;
                cover.Height = 183;
                Center(cover);
                cover.RenderTransformOrigin = new Point(.5, .9);
                cover.RenderTransform = new RotateTransform(-9 + 14 * i);
                Shadow(cover, 6, 14, .18);
                if (i != 0) continue;
                var sheet = new Grid();
                cover.Child = sheet;
                var spine = At(sheet, Box("#D69F62", 1), 14, 0);
                spine.Width = 2;
                spine.HorizontalAlignment = HorizontalAlignment.Left;
                var label = At(sheet, Box("#FFFCF5", 6), 34, 35, 18);
                label.Height = 50;
                label.VerticalAlignment = VerticalAlignment.Top;
                label.Child = I("edit", "#95633A", 26);
                var elastic = At(sheet, Box("#D56242", 1), 0, 0, 16);
                elastic.Width = 6;
                elastic.HorizontalAlignment = HorizontalAlignment.Right;
            }
            return;
        }
        for (int i = 0; i < plans.Count; i++)
        {
            var p = plans[i];
            bool active = p == plan;
            var item = At(shelf, new Grid { Height = 110 }, 12, 5, 18, 11);
            item.ContextMenu = PlanMenu(p);
            var page = At(item, Box(active ? "#DACFBA" : "#559AB7A3", 13), 3, 7, 3);
            Shadow(page, 4, 12, .12);
            var cover = At(item, Box(active ? "#FFFAED" : "#42668C7C", 13), 0, 0, 0, 4);
            cover.BorderBrush = C(active ? "#FAEACF" : "#48FFFFFF");
            cover.BorderThickness = new Thickness(1);
            var spine = At(item, Box(active ? "#D6BE9A" : "#48FFFFFF", 1), 15, 1, 0, 5);
            spine.HorizontalAlignment = HorizontalAlignment.Left;
            spine.Width = 1;
            var ribbon = At(item, new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M0,0 H16 V32 L8,26 0,32 Z"),
                Fill = C(new[] { "#D26B45", "#E1AE5A", "#7CA9D9", "#A692CD" }[i % 4])
            }, 0, 0, 19);
            ribbon.HorizontalAlignment = HorizontalAlignment.Right;
            ribbon.VerticalAlignment = VerticalAlignment.Top;
            var info = At(item, Stack(), 30, 0, 20, 4);
            info.VerticalAlignment = VerticalAlignment.Center;
            At(info, Txt(p.Title, 18, active ? "#332F27" : white, true), 0, 0, 22);
            var meta = At(info, new Grid(), 0, 9);
            string col = active ? "#63625B" : "#EBF6F0";
            var count = At(meta, Txt(p.Notes.Count + " 篇手记", 13, col));
            if (active) planCount = count;
            if (p.Tasks.Count > 0)
            {
                Right(At(meta, Txt("任务  " + p.CountText(), 13, col)));
                var track = At(info, Box(active ? "#EAE5D7" : "#43FFFFFF", 3), 0, 9);
                track.Height = 5;
                var bar = new Grid();
                track.Child = bar;
                int done = p.Tasks.Count(t => t.Done != "");
                bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(done, GridUnitType.Star) });
                bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(p.Tasks.Count - done, GridUnitType.Star) });
                At(bar, Box(active ? Accent : "#C2F0D2", 3));
            }
            var choose = At(item, Btn(null, () => ShowPlan(p, DateTime.Today), "Transparent",
                                      double.NaN, double.NaN, p.Title));
            if (active)
                choose.Loaded += delegate { choose.BringIntoView(); };
        }
    }

    ContextMenu NoteMenu(JournalPlan owner, string key, Action refresh, TextBox editor = null)
    {
        var actions = new ContextMenu { Style = (Style)FindResource("TaskActions") };
        if (editor != null)
        {
            // A custom TextBox menu replaces the built-in editing commands.
            Action<string, RoutedUICommand> add = (label, command) =>
            {
                var item = new MenuItem { Header = Txt(label, 14, ink), Command = command,
                                          CommandTarget = editor, Background = C(ActiveFill) };
                AutomationProperties.SetName(item, label);
                actions.Items.Add(item);
            };
            add("撤销", ApplicationCommands.Undo);
            add("剪切", ApplicationCommands.Cut);
            add("复制", ApplicationCommands.Copy);
            add("粘贴", ApplicationCommands.Paste);
            add("全选", ApplicationCommands.SelectAll);
            actions.Items.Add(new Separator { Style = new Style(typeof(Separator)), Margin = new Thickness(8, 3, 8, 3) });
        }
        var delete = new MenuItem { Header = Label("trash", "删除这篇手记", red), Background = C("#FCEDE9") };
        AutomationProperties.SetName(delete, "删除这篇手记");
        delete.Click += delegate
        {
            if (modal != null || page != JournalPage || plan != owner || !owner.Notes.ContainsKey(key))
                return;
            var date = DateTime.ParseExact(key, "yyyy-MM-dd", CultureInfo.InvariantCulture);
            ConfirmRemoval("删除这篇手记？", owner.Title + " · " + date.ToString("yyyy年M月d日", zh),
                "只删除当天的正文，保留计划、任务和完成记录。\n此操作无法撤销。", delegate
                {
                    string original;
                    if (!owner.Notes.TryGetValue(key, out original)) return true;
                    return ChangePlans(() => owner.Notes.Remove(key), () => owner.Notes[key] = original);
                }, delegate
                {
                    planCount.Text = owner.Notes.Count + " 篇手记";
                    refresh();
                });
        };
        actions.Items.Add(delete);
        return actions;
    }

    void WritePage(StackPanel paper)
    {
        var current = plan;
        var key = Entry.Day(journalDay);
        var card = At(paper, Box("#FFFEFA", 17), 10, 6, 20, 13);
        Shadow(card, 4, 14, .065);
        var content = Stack();
        card.Child = content;
        content.Margin = new Thickness(21, 15, 21, 14);
        var dates = At(content, new Grid { Height = 35 });
        var today = DateTime.Today;
        var picker = At(dates, DayPicker(journalDay, today));
        notePicker = picker;
        picker.Width = double.NaN;
        picker.HorizontalAlignment = HorizontalAlignment.Left;
        picker.Style = (Style)FindResource("JournalDate");
        AutomationProperties.SetName(picker, "手记日期");
        picker.CalendarClosed += delegate
        {
            if (page == JournalPage && picker == notePicker && picker.SelectedDate.HasValue &&
                picker.SelectedDate.Value != journalDay)
                ShowPlan(current, picker.SelectedDate.Value);
        };
        var turn = At(dates, Stack(true));
        Right(turn);
        var back = At(turn, Btn(Txt("今天", 13, Accent, true), () => ShowPlan(current, DateTime.Today),
                                ActiveFill, 50, 28, "回到今天"), 0, 0, 6);
        At(turn, Btn(I("left", muted, 18), () => ShowPlan(current, journalDay.AddDays(-1)),
                     "Transparent", 30, 30, "前一天")).IsEnabled = journalDay > new DateTime(1900, 1, 1);
        var next = At(turn, Btn(I("right", muted, 18), () => ShowPlan(current, journalDay.AddDays(1)),
                                "Transparent", 30, 30, "后一天"));
        At(content, Box("#EDEAE1", 0), 0, 9, 0, 12).Height = 1;
        string text;
        current.Notes.TryGetValue(key, out text);
        var writing = At(content, new Grid());
        var note = At(writing, PlainText(text ?? "", 100000, 16, "每日手记"));
        note.AcceptsReturn = true;
        note.VerticalContentAlignment = VerticalAlignment.Top;
        note.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        note.TextWrapping = TextWrapping.Wrap;
        note.MinHeight = 116;
        note.MaxHeight = 243;
        TextBlock.SetLineHeight(note, 27);
        var placeholder = At(writing, Txt("", 16, "#888A80"), 8, 2);
        // Keep the open page and caret at midnight. Only the date controls change.
        refreshJournalDate = now =>
        {
            picker.DisplayDateEnd = now;
            picker.Tag = (journalDay == now ? "今天   " : "") +
                journalDay.ToString(journalDay.Year == now.Year ? "M月d日  ddd" : "yyyy年M月d日  ddd", zh);
            back.Visibility = journalDay == now ? Visibility.Collapsed : Visibility.Visible;
            next.IsEnabled = journalDay < now;
            placeholder.Text = journalDay == now ? "今天做了什么？" : "这一天做了什么？";
        };
        refreshJournalDate(today);
        placeholder.VerticalAlignment = VerticalAlignment.Top;
        placeholder.IsHitTestVisible = false;
        placeholder.Visibility = note.Text == "" ? Visibility.Visible : Visibility.Collapsed;
        var results = At(content, Stack());
        refreshResults = delegate
        {
            results.Children.Clear();
            foreach (var task in current.Tasks.Where(t => t.Done == key))
            {
                var result = At(results, new Grid(), 0, 6);
                At(result, I("check", Accent, 17)).HorizontalAlignment = HorizontalAlignment.Left;
                At(result, Txt(task.Title, 13, Accent), 23).ToolTip = task.Title;
            }
        };
        refreshResults();
        var foot = At(content, new Grid(), 0, 13);
        var length = At(foot, Txt(note.Text.Trim().Length + " 字", 12, muted));
        saveState = At(foot, Txt(text == null ? "自动保存" : "已保存", 12, muted));
        Right(saveState);
        Action refresh = delegate
        {
            paper.Children.Clear();
            WritePage(paper);
        };
        Action updateMenus = delegate
        {
            bool exists = current.Notes.ContainsKey(key);
            if (exists == (card.ContextMenu != null)) return;
            card.ContextMenu = exists ? NoteMenu(current, key, refresh) : null;
            if (exists)
                note.ContextMenu = NoteMenu(current, key, refresh, note);
            else
                note.ClearValue(ContextMenuProperty);
        };
        updateMenus();
        note.TextChanged += delegate
        {
            bool blank = String.IsNullOrWhiteSpace(note.Text);
            if (blank)
                current.Notes.Remove(key);
            else
                current.Notes[key] = note.Text;
            updateMenus();
            planCount.Text = current.Notes.Count + " 篇手记";
            placeholder.Visibility = note.Text == "" ? Visibility.Visible : Visibility.Collapsed;
            length.Text = note.Text.Trim().Length + " 字";
            saveState.Text = "保存中…";
            noteDirty = true;
            journalTimer.Stop();
            journalTimer.Start();
        };
        WriteNoteHistory(At(paper, Stack()), current, key, (ScrollViewer)paper.Parent);
    }

    void WriteNoteHistory(StackPanel history, JournalPlan current, string key, ScrollViewer view)
    {
        var today = DateTime.Today;
        var days = current.Days().Where(k => k != key).ToList();
        if (days.Count == 0)
            return;
        // Keep the open editor, selection and undo history intact when another day is removed.
        Action refresh = delegate
        {
            history.Children.Clear();
            WriteNoteHistory(history, current, key, view);
        };
        At(history, Txt(journalDay == today ? "往日手记" : "其他日期", 15, "#566E63", true), 14, 11, 20, 6);
        foreach (var day in days.Take(historySize))
        {
            var date = DateTime.ParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture);
            var row = new Grid();
            var dateBox = At(row, Stack(), 7);
            dateBox.VerticalAlignment = VerticalAlignment.Center;
            dateBox.HorizontalAlignment = HorizontalAlignment.Left;
            At(dateBox, Number(date.ToString("MM.dd"), 17, "#40574C"));
            At(dateBox, Txt(date.ToString(date.Year == today.Year ? "ddd" : "yyyy 年", zh), 12, muted), 0, 2);
            var summary = At(row, Stack(), 81, 0, 30);
            summary.VerticalAlignment = VerticalAlignment.Center;
            string entry;
            if (current.Notes.TryGetValue(day, out entry))
                At(summary, Txt(entry.Trim().Replace("\r", "").Replace("\n", "  "), 15, ink));
            var tasks = current.Tasks.Where(t => t.Done == day).Select(t => t.Title).ToList();
            if (tasks.Count > 0)
                At(summary, Txt("完成  " + String.Join("、", tasks), 13, Accent), 0, 4);
            Right(At(row, I("right", "#9BABA0", 17), 0, 0, 5));
            var link = At(history, Btn(row, () => ShowPlan(current, date), "Transparent", double.NaN, 66, day), 10, 0, 20);
            if (entry != null)
                link.ContextMenu = NoteMenu(current, day, refresh);
            link.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            At(history, Box("#E2E7E1", 0), 16, 0, 24).Height = 1;
        }
        if (days.Count > historySize)
            Center(At(history, Btn("更早的记录", delegate
            {
                if (!SaveNote(true)) return;
                var offset = view.VerticalOffset;
                historySize += 30;
                refresh();
                view.ScrollToVerticalOffset(offset);
            }, white, 140, 34), 0, 10));
    }

    void RemovePlanTask(JournalPlan current, PlanTask task)
    {
        ConfirmRemoval("删除计划任务？", task.Title, "手记正文会保留。此操作无法撤销。",
            delegate
            {
                int index = current.Tasks.IndexOf(task);
                return ChangePlans(() => current.Tasks.RemoveAt(index), () => current.Tasks.Insert(index, task));
            }, delegate
            {
                if (current.PendingEdit == task)
                {
                    current.PendingEdit = null;
                    current.PendingTask = "";
                }
                if (page == JournalPage) DrawJournal();
                else Draw(DateTime.Now);
            });
    }

    void PlanTasks(StackPanel paper)
    {
        var current = plan;
        var box = At(paper, Box(white, 15), 10, 6, 20, 6);
        Shadow(box, 3, 12, .05);
        var line = new Grid { Height = 54 };
        box.Child = line;
        var slot = At(line, new Grid(), 43, 0, 66);
        var field = At(slot, PlainText("", 100, 15, "计划任务名称"));
        Hint(slot, field, "写下任务，按回车添加");
        var lead = At(line, I("add", Accent, 19), 16);
        lead.HorizontalAlignment = HorizontalAlignment.Left;
        PlanTask editingStep = current.PendingEdit;
        Action reset = delegate
        {
            editingStep = null;
            current.PendingEdit = null;
            field.Clear();
            field.Focus();
        };
        cancelTool = reset;
        Action submit = delegate
        {
            var title = field.Text.Trim();
            if (title == "") return;
            if (editingStep == null)
            {
                var step = new PlanTask { Title = title };
                if (!ChangePlans(() => current.Tasks.Add(step), () => current.Tasks.Remove(step))) return;
            }
            else
            {
                var original = editingStep.Title;
                if (!ChangePlans(() => editingStep.Title = title, () => editingStep.Title = original)) return;
            }
            current.PendingTask = "";
            current.PendingEdit = null;
            DrawJournal();
            journalTool.Focus();
        };
        journalTool = field;
        field.KeyDown += delegate(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) { e.Handled = true; submit(); }
        };
        var save = At(line, Btn(Txt("添加", 13, Accent, true), submit, ActiveFill, 49, 32, "保存计划任务"), 0, 0, 10);
        Right(save);
        save.Visibility = Visibility.Collapsed;
        field.TextChanged += delegate
        {
            current.PendingTask = field.Text;
            save.Content = Txt(editingStep == null ? "添加" : "保存", 13, Accent, true);
            save.Visibility = field.Text.Trim() == "" ? Visibility.Collapsed : Visibility.Visible;
        };
        field.Text = current.PendingTask;
        At(paper, Txt("勾选后，完成的任务会出现在今天的手记里。", 13, muted), 17, 10, 23, 10);
        foreach (var task in current.Tasks.OrderBy(t => t.Done != "").ThenByDescending(t => t.Done))
        {
            var row = At(paper, new Grid { Height = 58, Background = Brushes.Transparent }, 11, 0, 20);
            bool done = task.Done != "";
            var check = Box(done ? Accent : "#E0EAE5", 8);
            check.Width = check.Height = 26;
            check.Child = I("check", done ? white : "#779585", 19);
            var toggle = At(row, Btn(check, delegate
            {
                string old = task.Done;
                if (ChangePlans(() => task.Done = done ? "" : Entry.Day(DateTime.Today), () => task.Done = old))
                    DrawJournal();
            }, "Transparent", 38, 38, done ? "撤销完成" : "标为完成"));
            toggle.HorizontalAlignment = HorizontalAlignment.Left;
            Action edit = delegate
            {
                current.PendingEdit = editingStep = task;
                field.Text = task.Title;
                field.Focus();
                field.SelectAll();
            };
            Action remove = () => RemovePlanTask(current, task);
            var name = Txt(task.Title, 15, done ? muted : ink);
            if (done)
            {
                name.TextDecorations = TextDecorations.Strikethrough;
                Right(At(row, Txt(task.Done.Substring(5).Replace("-", "/") + " 完成", 12, muted), 0, 0, 40));
            }
            var editButton = At(row, Btn(name, edit, "Transparent", double.NaN, 34, task.Title), 47, 0, done ? 126 : 44);
            editButton.HorizontalAlignment = HorizontalAlignment.Left;
            Right(At(row, Btn(I("trash", muted, 17), remove, "Transparent", 32, 32, "删除计划任务")));
            row.ContextMenu = EditMenu(edit, remove, () => current.Tasks.Contains(task));
            At(paper, Box("#E2E7E1", 0), 16, 0, 24).Height = 1;
        }
    }
}
