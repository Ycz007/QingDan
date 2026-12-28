using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Automation;
using System.Globalization;

partial class Main
{
    TextBox draft;
    DatePicker draftDay;
    Popup clockPopup;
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

    static int MinuteOfDay(DateTime at)
    {
        return at.Hour * 60 + at.Minute;
    }
    static string ClockText(int value)
    {
        return (value / 60).ToString("00") + ":" + (value % 60).ToString("00");
    }
    sealed class ClockInput
    {
        public readonly TextBox Hour, Minute;
        public ClockInput(Main owner, string name, int value)
        {
            Hour = owner.PlainText("", 2, 14, name + "小时");
            Minute = owner.PlainText("", 2, 14, name + "分钟");
            Text = ClockText(value);
        }
        // The separator lives outside the input fields, including in partial drafts.
        public string Text
        {
            get { return Hour.Text + ":" + Minute.Text; }
            set
            {
                var parts = value.Replace('：', ':').Split(':');
                Hour.Text = parts[0];
                Minute.Text = parts.Length > 1 ? parts[1] : "";
            }
        }
        public static int? Part(TextBox box, int limit)
        {
            int number;
            return int.TryParse(box.Text, NumberStyles.None, CultureInfo.InvariantCulture, out number) &&
                number < limit ? (int?)number : null;
        }
        public int? Value
        {
            get { return Part(Hour, 24) * 60 + Part(Minute, 60); }
        }
        public void FocusPart()
        {
            var target = Part(Hour, 24).HasValue && !Part(Minute, 60).HasValue ? Minute : Hour;
            target.Focus();
            target.SelectAll();
        }
    }
    Border ClockField(string label, ClockInput field, Func<int> read, Action<int> change, Action submit)
    {
        var frame = Box("#FFFCFA", 8);
        frame.Width = 86;
        frame.Height = 34;
        frame.BorderThickness = new Thickness(1);
        frame.BorderBrush = C("#DDD7D2");
        var content = Stack(true);
        frame.Child = content;
        var digits = At(content, Stack(true), 4);
        At(digits, field.Hour);
        var separator = At(digits, Txt(":", 14, ink, true));
        separator.Width = 6;
        separator.TextAlignment = TextAlignment.Center;
        At(digits, field.Minute);
        var arrow = I("right", muted, 15);
        arrow.LayoutTransform = new RotateTransform(90);
        Button button = null;
        Action open = () => ChooseTime(button, label, read(), value => field.Text = ClockText(value));
        button = At(content, Btn(arrow, open, "Transparent", 26, 30, label));
        foreach (var box in new[] { field.Hour, field.Minute })
        {
            bool hour = box == field.Hour;
            box.Width = 24;
            box.TextAlignment = TextAlignment.Center;
            InputMethod.SetIsInputMethodEnabled(box, false);
            box.PreviewTextInput += delegate(object sender, TextCompositionEventArgs e)
            {
                e.Handled = !e.Text.All(c => c >= '0' && c <= '9');
            };
            DataObject.AddPastingHandler(box, delegate(object sender, DataObjectPastingEventArgs e)
            {
                var text = e.DataObject.GetData(DataFormats.UnicodeText) as string;
                if (String.IsNullOrEmpty(text) || text.Length > 2 || !text.All(c => c >= '0' && c <= '9'))
                    e.CancelCommand();
            });
            box.PreviewMouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
            {
                if (!box.IsKeyboardFocused)
                {
                    box.Focus();
                    e.Handled = true;
                }
            };
            box.GotKeyboardFocus += delegate
            {
                frame.BorderBrush = C(Accent);
                box.SelectAll();
            };
            box.LostKeyboardFocus += delegate
            {
                var number = ClockInput.Part(box, hour ? 24 : 60);
                if (number.HasValue && box.Text.Length == 1)
                    box.Text = number.Value.ToString("00");
                frame.BorderBrush = C(field.Value.HasValue ? "#DDD7D2" : red);
            };
            box.TextChanged += delegate { change(field.Value ?? read()); };
            box.PreviewKeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Down)
                    open();
                else if (e.Key == Key.Enter)
                    submit();
                else if (hour && e.Key == Key.Right && (box.SelectionLength > 0 || box.CaretIndex == box.Text.Length))
                    field.Minute.Focus();
                else if (!hour && e.Key == Key.Left && (box.SelectionLength > 0 || box.CaretIndex == 0))
                    field.Hour.Focus();
                else
                    return;
                e.Handled = true;
            };
        }
        button.Unloaded += delegate
        {
            if (clockPopup != null && clockPopup.PlacementTarget == button)
                clockPopup.IsOpen = false;
        };
        return frame;
    }
    void ChooseTime(Button anchor, string label, int value, Action<int> change)
    {
        if (clockPopup != null)
            clockPopup.IsOpen = false;
        var surface = new Grid();
        var panel = At(surface, Box(white, 16), 12, 6, 12, 14);
        Shadow(panel, 3, 12, .18);
        var content = At(surface, Stack(), 24, 16, 24, 26);
        content.Width = 320;
        var header = At(content, new Grid(), 4, 0, 4, 9);
        At(header, Txt(label, 13, muted, true)).HorizontalAlignment = HorizontalAlignment.Left;
        var tabs = At(header, Stack(true));
        Center(tabs);
        At(content, Box("#EEECEB", 0)).Height = 1;
        var values = At(content, new UniformGrid { Height = 192 }, 0, 8);
        var popup = new Popup { Child = surface, PlacementTarget = anchor, Placement = PlacementMode.Bottom,
                                HorizontalOffset = anchor.ActualWidth - 356, StaysOpen = false,
                                AllowsTransparency = true };
        clockPopup = popup;
        popup.Closed += delegate
        {
            if (clockPopup == popup)
                clockPopup = null;
        };
        Action<int> commit = result =>
        {
            popup.IsOpen = false;
            change(result);
            anchor.Focus();
        };
        Right(At(header, Btn(Txt("现在", 13, Accent, true), () => commit(MinuteOfDay(DateTime.Now)),
                             "Transparent", 48, 32, "选取当前时间")));
        // Keep the hour provisional until the user chooses a minute.
        int hour = value / 60, minute = value % 60;
        Action<bool> show = null;
        show = hours =>
        {
            tabs.Children.Clear();
            values.Children.Clear();
            At(tabs, Btn(Txt(hour.ToString("00"), 18, hours ? Accent : muted, true), () => show(true),
                         hours ? ActiveFill : "Transparent", 46, 34, "选择小时"));
            At(tabs, Txt(":", 16, muted, true), 4, 0, 4);
            At(tabs, Btn(Txt(minute.ToString("00"), 18, !hours ? Accent : muted, true), () => show(false),
                         !hours ? ActiveFill : "Transparent", 46, 34, "选择分钟"));
            values.Columns = hours ? 6 : 10;
            int current = hours ? hour : minute;
            for (int i = 0; i < (hours ? 24 : 60); i++)
            {
                int number = i;
                bool selectedValue = i == current, major = !hours && i % 5 == 0;
                var text = Txt(i.ToString("00"), hours ? 15 : 13,
                               selectedValue ? white : major ? Accent : ink, selectedValue || major);
                var cell = At(values, Btn(text, delegate {
                    if (hours)
                    {
                        hour = number;
                        show(false);
                    }
                    else
                        commit(hour * 60 + number);
                }, selectedValue ? Accent : major ? ActiveFill : "Transparent", double.NaN, double.NaN),
                1, 1, 1, 1);
                AutomationProperties.SetName(cell, text.Text + (hours ? "时" : "分"));
            }
            values.UpdateLayout();
            ((Button)values.Children[current]).Focus();
        };
        KeyboardNavigation.SetDirectionalNavigation(values, KeyboardNavigationMode.Contained);
        KeyboardNavigation.SetTabNavigation(surface, KeyboardNavigationMode.Cycle);
        surface.PreviewKeyDown += delegate(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                popup.IsOpen = false;
                anchor.Focus();
                e.Handled = true;
            }
        };
        show(true);
        popup.IsOpen = true;
        ((Button)values.Children[hour]).Focus();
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
        int startMinute = fresh ? MinuteOfDay(now) : t.Minute;
        int alarmMinute = !fresh && t.AlarmMinute >= 0 ? t.AlarmMinute : 17 * 60 + 30;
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
            startMinute = new[] { 7, 9, 14, 19 }[group] * 60;
            timeChosen = true;
        }
        var initialDay = picker.SelectedDate;
        int initialTime = startMinute, initialAlarm = alarmMinute;
        var startText = new ClockInput(this, "开始时间", startMinute);
        var alarmText = new ClockInput(this, "提醒时间", alarmMinute);
        alarmText.Hour.Foreground = alarmText.Minute.Foreground = C(Accent);
        alarmText.Hour.FontWeight = alarmText.Minute.FontWeight = FontWeights.Bold;
        int initialMode = mode;
        bool initialDaily = daily;
        if (saved != null)
        {
            title.Text = saved.Title;
            note.Text = saved.Note;
            picker.SelectedDate = String.IsNullOrEmpty(saved.Day)
                                      ? (DateTime?)null
                                      : DateTime.ParseExact(saved.Day, "yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (saved.FixedTime && saved.Time != null)
                startText.Text = saved.Time;
            startMinute = startText.Value ?? startMinute;
            timeChosen = true;
            alarmText.Text = saved.AlarmTime ?? (saved.Mode == fixedDailyMode ? startText.Text : alarmText.Text);
            alarmMinute = alarmText.Value ?? alarmMinute;
            daily = saved.Daily;
            mode = saved.Mode;
            remind = mode != 0;
            minutes.Text = saved.Custom;
        }
        Func<ClockInput> activeTime = () => mode == fixedDailyMode ? alarmText : startText;
        Action submit = delegate
        {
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
            if (!activeTime().Value.HasValue)
            {
                error("小时可填 00–23，分钟可填 00–59。");
                activeTime().FocusPart();
                return;
            }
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
                                    Minute = timeChosen ? startMinute : MinuteOfDay(DateTime.Now),
                                    AlarmMinute = alarmMinute,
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
        At(schedule, picker);
        Action previewTime = null;
        var time = At(schedule, ClockField("开始时间", startText, () => startMinute, value => {
            startMinute = value;
            timeChosen = true;
            warning.Visibility = Visibility.Collapsed;
            previewTime();
        }, submit), 6);
        var allDay = At(schedule, Txt("全天", 14, muted), 6);
        allDay.Width = 86;
        allDay.TextAlignment = TextAlignment.Center;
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
        var alarm = At(intervals, ClockField("提醒时间", alarmText, () => alarmMinute, value => {
            alarmMinute = value;
            warning.Visibility = Visibility.Collapsed;
            previewTime();
        }, submit), 8);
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

        previewTime = delegate
        {
            int? n = readInterval();
            indicator.Visibility = remind ? Visibility.Visible : Visibility.Collapsed;
            if (!activeTime().Value.HasValue)
            {
                hint.Text = "请检查小时和分钟";
                return;
            }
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
            if (!picker.SelectedDate.HasValue)
            {
                hint.Text = "请检查开始日期";
                return;
            }
            DateTime clock = previewAt ?? DateTime.Now;
            var test = new Entry { Minute = timeChosen ? startMinute : MinuteOfDay(clock), Daily = daily,
                                   AlarmMinute = alarmMinute,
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
            {
                startMinute = MinuteOfDay(DateTime.Now);
                startText.Text = ClockText(startMinute);
            }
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
                       startText.FocusPart();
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
                At(repeats, Option(every ? "每天" : "单次", daily == every, 58, delegate {
                       daily = every;
                       if (!daily && mode == fixedDailyMode)
                       {
                           mode = 0;
                           remind = false;
                       }
                       state();
                   }));
            }
            bool fixedMode = mode == fixedDailyMode;
            startLabel.Text = fixedMode ? "日期" : "开始";
            time.Visibility = fixedMode ? Visibility.Collapsed : Visibility.Visible;
            alarm.Visibility = allDay.Visibility = fixedMode ? Visibility.Visible : Visibility.Collapsed;
            string[] modes = { "关闭", "30 分钟", "1 小时", "自定义", "每天定点" };
            int[] widths = mode == 3 || fixedMode ? new[] { 40, 52, 46, 52, 64 } : new[] { 46, 64, 59, 62, 76 };
            for (int i = 0; i < modes.Length; i++)
            {
                int choice = i;
                At(choices, Option(modes[i], mode == i, widths[i], delegate {
                       mode = choice;
                       remind = choice != 0;
                       if (mode == fixedDailyMode)
                           daily = true;
                       state();
                       if (mode == fixedDailyMode)
                           alarmText.FocusPart();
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
        minutes.TextChanged += delegate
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
                         picker.SelectedDate != initialDay || startText.Text != ClockText(initialTime) || daily != initialDaily ||
                         alarmText.Text != ClockText(initialAlarm) ||
                         mode != initialMode || (mode == 3 && minutes.Text != interval.ToString());
            if (!dirty && saved == null)
                return null;
            return new EditorBuffer { Title = title.Text,
                                      Note = note.Text,
                                      Day =
                                          picker.SelectedDate.HasValue ? Entry.Day(picker.SelectedDate.Value) : "",
                                      Time = startText.Text,
                                      AlarmTime = alarmText.Text,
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
