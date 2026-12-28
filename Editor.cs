using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Automation;
using System.Globalization;

partial class Main
{
    TextBox draft;
    DatePicker draftDay;
    Entry editing;
    Func<EditorBuffer> readBuffer;
    Func<bool> expandedEditor;
    bool HasOpenEditor()
    {
        return expandedEditor != null && expandedEditor();
    }
    bool KeepDraft()
    {
        if (page == JournalPage)
            return SaveNote(true);
        if (readBuffer == null)
            return true;
        var value = readBuffer();
        if (value == null)
            return true;
        var old = editing == null ? book.Pending : editing.Pending;
        if (editing == null)
            book.Pending = value;
        else
            editing.Pending = value;
        if (Save())
            return true;
        if (editing == null)
            book.Pending = old;
        else
            editing.Pending = old;
        return false;
    }
    void CancelEdit()
    {
        var old = editing == null ? book.Pending : editing.Pending;
        if (old != null)
        {
            if (editing == null)
                book.Pending = null;
            else
                editing.Pending = null;
            if (!Save())
            {
                if (editing == null)
                    book.Pending = old;
                else
                    editing.Pending = old;
                return;
            }
        }
        ResetEditor();
        Draw(DateTime.Now);
    }
    void FoldEditor()
    {
        if (!HasOpenEditor() || !KeepDraft())
            return;
        Keyboard.ClearFocus();
        ResetEditor();
        Draw(DateTime.Now);
    }
    bool HandleBlank(DependencyObject source)
    {
        if (modal != null || !HasOpenEditor() || source == null)
            return false;
        // Do not fold for the editor, the calendar popup, buttons, scrollbar or window chrome.
        var v = source;
        while (v != null && v != root)
        {
            if (v == input || v is System.Windows.Controls.Primitives.ButtonBase ||
                v is System.Windows.Controls.Primitives.ScrollBar || v is TextBox ||
                v is System.Windows.Controls.Primitives.Thumb || v is DatePicker || !(v is Visual))
                return false;
            v = VisualTreeHelper.GetParent(v);
        }
        if (v != root)
            return false;
        FoldEditor();
        return true;
    }
    void BeginAdd()
    {
        if (page == 3 || page == JournalPage)
            OpenSection(0);
        if (page == JournalPage)
            return;
        if (editing != null)
        {
            if (!KeepDraft())
                return;
            ResetEditor();
            Draw(DateTime.Now);
        }
        if (readBuffer == null && book.Pending != null)
            Edit(null, true, null, true);
        else
            draft.Focus();
    }
    void ResetEditor()
    {
        Edit(null, false);
    }
    TextBox PlainText(string value, int limit, double size, string label)
    {
        var tb = new TextBox { Text = value,
                               MaxLength = limit,
                               FontSize = size,
                               Foreground = C(ink),
                               CaretBrush = C(Accent),
                               Padding = new Thickness(0),
                               Background = Brushes.Transparent,
                               BorderThickness = new Thickness(0),
                               VerticalContentAlignment = VerticalAlignment.Center };
        tb.Style = (Style)Application.Current.FindResource("Plain");
        AutomationProperties.SetName(tb, label);
        return tb;
    }
    static void Hint(Grid p, TextBox field, string hint)
    {
        // Leave room for the caret, including wider Windows accessibility settings.
        double inset = Math.Max(6, Math.Ceiling(SystemParameters.CaretWidth) + 4);
        var placeholder = At(p, Txt(hint, field.FontSize, muted), inset);
        placeholder.IsHitTestVisible = false;
        Action update = () => placeholder.Visibility =
            field.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        field.TextChanged += delegate
        {
            update();
        };
        update();
    }
    Button Option(string label, bool active, double width, Action choose)
    {
        var b = Btn(Txt(label, 12.5, active ? Accent : muted, active), choose, active ? white : "Transparent",
                    width, 28);
        AutomationProperties.SetName(b, label);
        if (active)
            Shadow(b, 1, 3, .09);
        return b;
    }

    DatePicker DayPicker(DateTime day, DateTime lastDay)
    {
        var picker =
            new DatePicker { SelectedDate = day,
                             Height = 34,
                             Width = 150,
                             FontSize = 13,
                             DisplayDateStart = new DateTime(1900, 1, 1),
                             DisplayDateEnd = lastDay,
                             FirstDayOfWeek = DayOfWeek.Monday };
        var calendar = new Style(typeof(System.Windows.Controls.Calendar),
                                 (Style)Application.Current.FindResource("TaskCalendar"));
        calendar.Resources["DayAccent"] = C(Accent);
        calendar.Resources["DayTint"] = C(ActiveFill);
        calendar.Setters.Add(new EventSetter(Button.ClickEvent, new RoutedEventHandler(delegate(object sender, RoutedEventArgs e)
        {
            var button = e.OriginalSource as Button;
            if (button == null || button.Name != "TodayButton")
                return;
            picker.SelectedDate = DateTime.Today;
            picker.DisplayDate = DateTime.Today;
            picker.IsDropDownOpen = false;
            picker.Focus();
            e.Handled = true;
        })));
        picker.CalendarStyle = calendar;
        return picker;
    }

    void Edit(Entry t, bool focus = true, DateTime? previewAt = null, bool resume = false)
    {
        bool fresh = t == null;
        if (!fresh && editing == t && readBuffer != null)
        {
            draft.Focus();
            return;
        }
        if (!fresh && HasOpenEditor())
        {
            if (!KeepDraft())
                return;
            Draw(DateTime.Now);
        }
        readBuffer = null;
        expandedEditor = null;
        var saved = fresh ? (resume ? book.Pending : null) : t.Pending;
        editing = t;
        var now = previewAt ?? DateTime.Now;
        var title = PlainText(fresh ? "" : t.Title, 90, 16, "任务名称");
        draft = title;
        var note = PlainText(fresh ? "" : t.Note, 1500, 14, "备注");
        note.AcceptsReturn = true;
        note.TextWrapping = TextWrapping.Wrap;
        note.MaxHeight = 60;
        note.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        var picker = DayPicker(fresh ? (page == 0 || page == 2 ? selected : now.Date) : t.Since(),
                               new DateTime(9998, 12, 31));
        draftDay = picker;
        var time = new TextBox { Text = (fresh ? now : t.Begins(now)).ToString("HH:mm"),
                                 Height = 34,
                                 Width = 75,
                                 MaxLength = 5,
                                 FontSize = 14,
                                 Padding = new Thickness(8, 0, 8, 0) };
        AutomationProperties.SetName(time, "开始时间");
        bool daily = fresh ? page == 1 : t.Daily, remind = fresh || t.Remind;
        int interval = fresh ? 60 : t.IntervalMinutes;
        // Codes 0–3 are also stored in existing editor drafts.
        const int fixedDailyMode = 4;
        int mode = !remind ? 0 : !fresh && t.FixedDaily ? fixedDailyMode :
                   interval == 30 ? 1 : interval == 60 ? 2 : 3;
        var minutes =
            PlainText(interval != 30 && interval != 60 ? interval.ToString() : "", 5, 14, "自定义提醒分钟数");
        Func<int?> readInterval = delegate
        {
            if (mode == 0 || mode == fixedDailyMode)
                return Entry.ValidInterval(interval, daily) ? interval : 60;
            if (mode == 1)
                return 30;
            if (mode == 2)
                return 60;
            int n;
            return int.TryParse(minutes.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out n) &&
                           Entry.ValidInterval(n, daily)
                       ? (int?)n
                       : null;
        };
        var warning = Txt("", 13, red);
        warning.Visibility = Visibility.Collapsed;
        Action<string> error = msg =>
        {
            warning.Text = msg;
            warning.Visibility = Visibility.Visible;
        };
        picker.DateValidationError += delegate(object sender, DatePickerDateValidationErrorEventArgs e)
        {
            e.ThrowException = false;
            error("请检查开始日期。");
        };
        bool timeChosen = !fresh;
        bool slotTime = fresh && page == 1 && group >= 0;
        if (slotTime)
        {
            time.Text = new[] { "07:00", "09:00", "14:00", "19:00" }[group];
            timeChosen = true;
        }
        var initialDay = picker.SelectedDate;
        var initialTime = time.Text;
        int initialMode = mode;
        bool initialDaily = daily;
        if (saved != null)
        {
            title.Text = saved.Title;
            note.Text = saved.Note;
            picker.SelectedDate = String.IsNullOrEmpty(saved.Day)
                                      ? (DateTime?)null
                                      : DateTime.ParseExact(saved.Day, "yyyy-MM-dd", CultureInfo.InvariantCulture);
            time.Text = saved.Time;
            timeChosen = saved.FixedTime;
            daily = saved.Daily;
            mode = saved.Mode;
            remind = mode != 0;
            minutes.Text = saved.Custom;
        }
        time.TextChanged += delegate
        {
            timeChosen = true;
        };
        Action submit = delegate
        {
            DateTime tm;
            if (String.IsNullOrWhiteSpace(title.Text))
            {
                title.Focus();
                return;
            }
            if (!picker.SelectedDate.HasValue)
            {
                error("请选择开始日期。");
                return;
            }
            if (!DateTime.TryParseExact(time.Text.Trim().Replace('：', ':'), new[] { "H:mm", "HH:mm" },
                                        CultureInfo.InvariantCulture, DateTimeStyles.None, out tm))
            {
                error("请用 24 小时制，例如 09:30。");
                time.Focus();
                return;
            }
            if (!timeChosen)
                tm = DateTime.Now;
            var setting = readInterval();
            if (!setting.HasValue)
            {
                error(daily ? "每日任务请输入 1 到 1439 之间的整数分钟。" : "请输入 1 到 99999 之间的整数分钟。");
                minutes.Focus();
                minutes.SelectAll();
                return;
            }
            var entry = new Entry { Title = title.Text.Trim(),
                                    IntervalMinutes = setting.Value,
                                    FixedDaily = mode == fixedDailyMode,
                                    Note = note.Text.Trim(),
                                    Daily = daily,
                                    Remind = remind,
                                    Minute = tm.Hour * 60 + tm.Minute,
                                    Start = Entry.Day(picker.SelectedDate.Value) };
            var index = fresh ? book.Items.Count : book.Items.IndexOf(t);
            if (!fresh)
            {
                entry.Done = new System.Collections.Generic.List<string>(t.Done);
                if (t.Daily != entry.Daily || entry.Since() > DateTime.Today && t.Start != entry.Start)
                {
                    if (t.Done.Count > 0 &&
                        MessageBox.Show(this, "变更重复方式或移至未来会重置本任务的完成记录，继续吗？", "晴单",
                                        MessageBoxButton.YesNo, MessageBoxImage.Question,
                                        MessageBoxResult.No) != MessageBoxResult.Yes)
                        return;
                    entry.Done.Clear();
                }
                entry.CarryLastFrom(t);
                book.Items[index] = entry;
            }
            else
                book.Items.Add(entry);
            var previousDraft = book.Pending;
            if (fresh)
                book.Pending = null;
            if (!Save())
            {
                book.Pending = previousDraft;
                if (fresh)
                    book.Items.Remove(entry);
                else
                    book.Items[index] = t;
                return;
            }
            readBuffer = null;
            if (page == 2)
            {
                if (fresh || entry.Start != t.Start)
                    selected = entry.Since();
                Go(2);
            }
            else
            {
                if (page == 1 && group >= 0 && Slot(entry) != group)
                    group = -1;
                selected = entry.Since() > DateTime.Today ? entry.Since() : DateTime.Today;
                Go(page == 1 && entry.Daily ? 1 : 0);
            }
            if (fresh)
                draft.Focus();
        };
        title.KeyDown += delegate(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                submit();
            }
        };
        editorHost.Children.Clear();
        var editor = At(editorHost, Stack(), 6, 0, 6, 0);
        if (fresh && !resume && book.Pending != null)
        {
            var bar = At(editor, new Grid { Height = 48 });
            At(bar, I("note", Accent, 18)).HorizontalAlignment = HorizontalAlignment.Left;
            At(bar,
               Txt(String.IsNullOrWhiteSpace(book.Pending.Title) ? "新任务草稿" : book.Pending.Title, 15, ink,
                   true),
               30, 0, 110);
            Right(At(bar, Btn(Txt("继续草稿", 13, Accent, true), () => Edit(null, true, null, true), ActiveFill,
                              91, 32, "继续草稿")));
            if (page == 3)
                input.Visibility = Visibility.Collapsed;
            return;
        }
        var first = At(editor, new Grid { Height = 48 });
        var textSlot = At(first, new Grid(), 32, 0, 143);
        At(textSlot, title);
        Hint(textSlot, title, "写下任务，按回车添加");
        var lead = At(first, Btn(I(fresh ? "add" : "edit", Accent, 19), () => title.Focus(), "Transparent", 25, 32,
                                 "输入任务"));
        lead.HorizontalAlignment = HorizontalAlignment.Left;
        var tools = At(first, Stack(true));
        Right(tools);
        var memo = At(editor, new Grid { MinHeight = 28 }, 32, 0, 10, 6);
        At(memo, note);
        Hint(memo, note, "写点备注…");
        memo.Visibility = note.Text == "" ? Visibility.Collapsed : Visibility.Visible;
        var options = At(editor, Stack(), 2, 0, 2, 0);
        options.Visibility = (!fresh || resume) ? Visibility.Visible : Visibility.Collapsed;
        var schedule = At(options, Stack(true), 0, 1, 0, 9);
        var startLabel = At(schedule, Txt("开始", 13, muted, true));
        startLabel.Width = 49;
        picker.Width = 131;
        time.Width = 66;
        time.TextAlignment = TextAlignment.Center;
        At(schedule, picker);
        At(schedule, time, 6);
        var recurrence = At(schedule, Box("#F4F3F2", 9), 10);
        recurrence.Padding = new Thickness(3);
        var repeats = Stack(true);
        recurrence.Child = repeats;
        var intervals = At(options, Stack(true), 0, 0, 0, 11);
        At(intervals, Txt("提醒", 13, muted, true)).Width = 49;
        var segment = At(intervals, Box("#F4F3F2", 9));
        segment.Padding = new Thickness(3);
        var choices = Stack(true);
        segment.Child = choices;
        var custom = At(intervals, Box("#FCFCFC", 8), 8);
        custom.Width = 90;
        custom.Height = 34;
        custom.BorderBrush = C("#D8D4CF");
        custom.BorderThickness = new Thickness(1);
        var inner = new Grid();
        custom.Child = inner;
        At(inner, minutes, 7, 0, 35);
        Right(At(inner, Txt("分钟", 12, muted), 0, 0, 7));
        minutes.TextAlignment = TextAlignment.Center;
        minutes.GotKeyboardFocus += delegate
        {
            custom.BorderBrush = C(Accent);
        };
        minutes.LostKeyboardFocus += delegate
        {
            custom.BorderBrush = C("#D8D4CF");
        };
        var rule = At(options, Box("#EEECEB", 0));
        rule.Height = 1;
        At(editor, warning, 2, 5, 0, 3);
        var foot = At(editor, new Grid(), 2, 8, 0, 8);
        var preview = At(foot, Stack(true), 0, 0, 144);
        var indicator = At(preview, I("bell", Accent, 15), 0, 0, 6);
        var hint = At(preview, Txt("", 12.5, muted));
        var actions = At(foot, Stack(true));
        Right(actions);
        At(actions,
           Btn(Txt(saved == null ? "取消" : "放弃草稿", 13, muted), CancelEdit, "Transparent", 66, 33, "取消编辑"),
           0, 0, 5);
        var save = At(actions, Btn(Txt(fresh ? "添加" : "保存", 13, white, true), submit, Accent, 73, 33));
        AutomationProperties.SetName(save, fresh ? "添加任务" : "保存任务");

        Action previewTime = delegate
        {
            int? n = readInterval();
            DateTime tm;
            indicator.Visibility = remind ? Visibility.Visible : Visibility.Collapsed;
            if (!remind)
            {
                hint.Text = "不发送提醒";
                return;
            }
            if (!n.HasValue)
            {
                hint.Text = daily ? "请输入 1–1439 分钟" : "请输入正整数分钟";
                return;
            }
            if (!picker.SelectedDate.HasValue ||
                !DateTime.TryParseExact(time.Text.Trim().Replace('：', ':'), new[] { "H:mm", "HH:mm" },
                                        CultureInfo.InvariantCulture, DateTimeStyles.None, out tm))
            {
                hint.Text = "请检查开始时间";
                return;
            }
            DateTime clock = previewAt ?? DateTime.Now;
            if (!timeChosen)
                tm = clock;
            var test = new Entry { Minute = tm.Hour * 60 + tm.Minute, Daily = daily,
                                   FixedDaily = mode == fixedDailyMode,
                                   Start = Entry.Day(picker.SelectedDate.Value), IntervalMinutes = n.Value };
            if (!fresh)
            {
                test.CarryLastFrom(t);
                if (daily == t.Daily && (test.Start == t.Start || test.Since() <= clock.Date))
                    test.Done = t.Done;
                if (test.Finished(clock))
                {
                    hint.Text = test.FixedDaily ? "今天已完成，明天再提醒" :
                                daily ? "本轮已完成" : "已完成，提醒已停止";
                    return;
                }
            }
            var due = test.Next(clock);
            string day = due.Date == clock.Date ? (test.FixedDaily ? "今天 " : "")
                         : due.Date == clock.Date.AddDays(1) ? "明天 " : due.ToString("M/d ");
            hint.Text = (due <= clock ? "已到提醒时间" : "下次提醒  " + day + due.ToString("HH:mm")) +
                        (test.FixedDaily ? "  ·  每天一次" : "");
        };
        Action updateFoot = delegate
        {
            bool expanded = options.Visibility == Visibility.Visible;
            foot.Visibility =
                !fresh || title.Text.Trim() != "" || expanded || memo.Visibility == Visibility.Visible
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            save.IsEnabled = !String.IsNullOrWhiteSpace(title.Text);
            previewTime();
        };
        Action state = null;
        Action showOptions = delegate
        {
            if (!timeChosen)
                time.Text = DateTime.Now.ToString("HH:mm");
            timeChosen = true;
            options.Visibility = Visibility.Visible;
            state();
        };
        Action showNote = delegate
        {
            memo.Visibility = memo.Visibility == Visibility.Collapsed ? Visibility.Visible : Visibility.Collapsed;
            state();
            if (memo.IsVisible)
                note.Focus();
        };
        state = delegate
        {
            warning.Visibility = Visibility.Collapsed;
            bool expanded = options.Visibility == Visibility.Visible;
            tools.Children.Clear();
            title.FontSize = expanded ? 17 : 16;
            title.FontWeight = expanded ? FontWeights.Bold : FontWeights.Normal;
            if (!expanded)
            {
                At(tools, Btn(I("calendar", muted, 18), delegate {
                       showOptions();
                       time.Focus();
                       time.SelectAll();
                   }, "Transparent", 33, 34, "开始日期和时间"));
                At(tools, Btn(I("repeat", daily ? Accent : muted, 18), delegate {
                       daily = !daily;
                       showOptions();
                       title.Focus();
                   }, "Transparent", 33, 34, "设置重复"));
                At(tools, Btn(I(remind ? "bell" : "off", remind ? Accent : muted, 18), showOptions, "Transparent",
                              33, 34, "设置提醒"));
                At(tools, Btn(I("note", muted, 18), showNote, "Transparent", 33, 34, "备注"));
            }
            else
            {
                At(tools,
                   Btn(Label("note", memo.Visibility == Visibility.Visible ? "收起备注" : "备注", muted, 12.5),
                       showNote, "Transparent", 82, 30, "切换备注"));
                if (!fresh)
                    At(tools, Btn(I("trash", "#A46256", 17), () => AskDelete(t), "Transparent", 30, 30, "删除任务"));
            }
            repeats.Children.Clear();
            choices.Children.Clear();
            for (int i = 0; i < 2; i++)
            {
                bool every = i == 1;
                At(repeats, Option(every ? "每天" : "单次", daily == every, 63, delegate {
                       daily = every;
                       if (!daily && mode == fixedDailyMode)
                       {
                           mode = 0;
                           remind = false;
                       }
                       state();
                   }));
            }
            startLabel.Text = mode == fixedDailyMode ? "时间" : "开始";
            time.ToolTip = mode == fixedDailyMode ? "每天在这个时间提醒一次" : "开始时间";
            time.Foreground = C(mode == fixedDailyMode ? Accent : ink);
            string[] modes = { "关闭", "30 分钟", "1 小时", "自定义", "每天定点" };
            int[] widths = mode == 3 ? new[] { 40, 52, 46, 52, 64 } : new[] { 46, 64, 59, 62, 76 };
            for (int i = 0; i < modes.Length; i++)
            {
                int choice = i;
                At(choices, Option(modes[i], mode == i, widths[i], delegate {
                       mode = choice;
                       remind = choice != 0;
                       if (mode == fixedDailyMode)
                       {
                           daily = true;
                           timeChosen = true;
                       }
                       state();
                       if (mode == fixedDailyMode)
                       {
                           time.Focus();
                           time.SelectAll();
                       }
                       else if (mode == 3)
                       {
                           minutes.Focus();
                           minutes.SelectAll();
                       }
                   }));
            }
            custom.Visibility = mode == 3 ? Visibility.Visible : Visibility.Collapsed;
            updateFoot();
        };
        minutes.KeyDown += delegate(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                submit();
            }
        };
        time.KeyDown += delegate(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                submit();
            }
        };
        minutes.TextChanged += delegate
        {
            warning.Visibility = Visibility.Collapsed;
            previewTime();
        };
        time.TextChanged += delegate
        {
            warning.Visibility = Visibility.Collapsed;
            previewTime();
        };
        picker.SelectedDateChanged += delegate
        {
            warning.Visibility = Visibility.Collapsed;
            previewTime();
        };
        title.TextChanged += delegate
        {
            updateFoot();
        };
        state();
        expandedEditor = () => foot.Visibility == Visibility.Visible || !fresh;
        readBuffer = delegate
        {
            bool dirty = title.Text != (fresh ? "" : t.Title) || note.Text != (fresh ? "" : t.Note) ||
                         picker.SelectedDate != initialDay || time.Text != initialTime || daily != initialDaily ||
                         mode != initialMode || (mode == 3 && minutes.Text != interval.ToString());
            if (!dirty && saved == null)
                return null;
            return new EditorBuffer { Title = title.Text,
                                      Note = note.Text,
                                      Day =
                                          picker.SelectedDate.HasValue ? Entry.Day(picker.SelectedDate.Value) : "",
                                      Time = time.Text,
                                      FixedTime = timeChosen,
                                      Daily = daily,
                                      Mode = mode,
                                      Custom = minutes.Text };
        };
        if (page == 3)
            this.input.Visibility = fresh ? Visibility.Collapsed : Visibility.Visible;
        if (focus)
        {
            title.Focus();
            title.CaretIndex = title.Text.Length;
        }
    }
}
