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
    void BeginAdd()
    {
        if (page == 3)
            OpenSection(0);
        if (editing != null)
            ResetEditor();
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
        var placeholder = At(p, Txt(hint, field.FontSize, muted));
        placeholder.IsHitTestVisible = false;
        Action update = () => placeholder.Visibility =
            field.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        field.TextChanged += delegate
        {
            update();
        };
        update();
    }
    void Edit(Entry t, bool focus = true)
    {
        bool fresh = t == null;
        editing = t;
        var now = DateTime.Now;
        var title = PlainText(fresh ? "" : t.Title, 90, 16, "任务名称");
        draft = title;
        var note = PlainText(fresh ? "" : t.Note, 1500, 14, "备注");
        note.AcceptsReturn = true;
        note.TextWrapping = TextWrapping.Wrap;
        note.MaxHeight = 60;
        note.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        var picker =
            new DatePicker { SelectedDate = fresh ? (page == 0 || page == 2 ? selected : now.Date) : t.Since(),
                             Height = 34,
                             Width = 150,
                             FontSize = 13,
                             DisplayDateStart = new DateTime(1900, 1, 1),
                             DisplayDateEnd = new DateTime(9998, 12, 31),
                             FirstDayOfWeek = DayOfWeek.Monday };
        draftDay = picker;
        var time = new TextBox { Text = (fresh ? now : t.Begins(now)).ToString("HH:mm"),
                                 Height = 34,
                                 Width = 75,
                                 MaxLength = 5,
                                 FontSize = 14,
                                 Padding = new Thickness(8, 0, 8, 0) };
        AutomationProperties.SetName(time, "开始时间");
        bool daily = fresh ? page == 1 : t.Daily, remind = fresh || t.Remind;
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
            var entry = new Entry { Title = title.Text.Trim(),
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
                if (t.Minute == entry.Minute && t.Start == entry.Start && t.Daily == entry.Daily)
                    entry.Last = t.Last;
                book.Items[index] = entry;
            }
            else
                book.Items.Add(entry);
            if (!Save())
            {
                if (fresh)
                    book.Items.Remove(entry);
                else
                    book.Items[index] = t;
                return;
            }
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
        Action remove = delegate
        {
            if (fresh || MessageBox.Show(this, "删除这项任务及其全部完成记录？", "晴单", MessageBoxButton.YesNo,
                                         MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
                return;
            int index = book.Items.IndexOf(t);
            book.Items.Remove(t);
            if (!Save())
            {
                book.Items.Insert(index, t);
                return;
            }
            Go(page);
        };
        editorHost.Children.Clear();
        var editor = At(editorHost, Stack());
        var first = At(editor, new Grid { Height = 46 });
        var input = At(first, new Grid(), 32, 0, 155);
        At(input, title);
        Hint(input, title, "写下任务，按回车添加");
        var start = At(first, Btn(I(fresh ? "add" : "edit", Accent, 20), () => title.Focus(), "Transparent", 28,
                                  34, "输入任务"));
        start.HorizontalAlignment = HorizontalAlignment.Left;
        var tools = At(first, Stack(true));
        Right(tools);
        var memo = At(editor, new Grid { MinHeight = 30 }, 32, 0, 16, 6);
        At(memo, note);
        Hint(memo, note, "写点备注…");
        memo.Visibility = note.Text == "" ? Visibility.Collapsed : Visibility.Visible;
        var options = At(editor, Stack(true), 32, 4, 0, 8);
        At(options, picker);
        At(options, time, 8);
        var hint = At(options, Txt("", 12, muted), 12);
        Action refresh = delegate
        {
            DateTime tm;
            if (!DateTime.TryParseExact(time.Text.Trim().Replace('：', ':'), new[] { "H:mm", "HH:mm" },
                                        CultureInfo.InvariantCulture, DateTimeStyles.None, out tm))
            {
                hint.Text = "例如 09:30";
                return;
            }
            hint.Text = (daily ? "每天 · " : "") + (remind ? "每小时提醒" : "关闭提醒");
        };
        time.TextChanged += delegate
        {
            refresh();
        };
        refresh();
        options.Visibility = fresh && !slotTime ? Visibility.Collapsed : Visibility.Visible;
        At(tools, Btn(I("calendar"), delegate {
               options.Visibility =
                   options.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
               if (options.IsVisible)
               {
                   if (!timeChosen)
                       time.Text = DateTime.Now.ToString("HH:mm");
                   timeChosen = true;
                   time.Focus();
                   time.SelectAll();
               }
           }, "Transparent", 34, 34, "开始日期和时间"));
        var repeat = At(tools, Btn(null, delegate {}, "Transparent", 34, 34));
        var bell = At(tools, Btn(null, delegate {}, "Transparent", 34, 34));
        Action state = delegate
        {
            repeat.Content = I("repeat", daily ? Accent : muted, 18);
            repeat.ToolTip = daily ? "每天重复，点击改为单次" : "单次，点击改为每天重复";
            bell.Content = I(remind ? "bell" : "off", remind ? Accent : muted, 18);
            bell.ToolTip = remind ? "未完成时每小时提醒，点击关闭" : "点击开启每小时提醒";
            refresh();
        };
        state();
        repeat.Click += delegate
        {
            daily = !daily;
            if (!timeChosen)
                time.Text = DateTime.Now.ToString("HH:mm");
            options.Visibility = Visibility.Visible;
            state();
            title.Focus();
        };
        bell.Click += delegate
        {
            remind = !remind;
            state();
            title.Focus();
        };
        At(tools, Btn(I("note", muted, 18), delegate {
               memo.Visibility =
                   memo.Visibility == Visibility.Collapsed ? Visibility.Visible : Visibility.Collapsed;
               if (memo.IsVisible)
                   note.Focus();
           }, "Transparent", 34, 34, "备注"));
        At(editor, warning, 32, 0, 0, 6);
        var foot = At(editor, new Grid(), 32, 1, 3, 9);
        if (!fresh)
            At(foot, Btn(I("trash", red, 17), remove, "Transparent", 30, 32, "删除任务")).HorizontalAlignment =
                HorizontalAlignment.Left;
        var actions = At(foot, Stack(true));
        Right(actions);
        At(actions, Btn("取消", ResetEditor, "Transparent", 64, 32));
        At(actions, Btn(Txt(fresh ? "添加" : "保存", 13, white, true), submit, Accent, 68, 32));
        Action update = () => foot.Visibility =
            (!fresh || title.Text.Trim() != "" || options.Visibility == Visibility.Visible ||
             memo.Visibility == Visibility.Visible)
                ? Visibility.Visible
                : Visibility.Collapsed;
        title.TextChanged += delegate
        {
            update();
        };
        options.IsVisibleChanged += delegate
        {
            update();
        };
        memo.IsVisibleChanged += delegate
        {
            update();
        };
        update();

        if (page == 3)
            this.input.Visibility = fresh ? Visibility.Collapsed : Visibility.Visible;
        if (focus)
        {
            title.Focus();
            title.CaretIndex = title.Text.Length;
        }
    }
}
