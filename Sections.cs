using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Automation;
using System.Globalization;

partial class Main
{
    Grid homeRail, pageRail, sheet;
    Border input;
    int group = -1;
    int historyLimit = 50;
    DateTime? historyDay;
    bool annual;
    DateTime period = DateTime.Today;
    static readonly string[] Accents = { blue, "#265ACC", "#2A5FA6", "#524BC0", "#286954" };
    static readonly string[] Fills = { "#F4E8DF", "#E0E9FB", "#DCEAF8", "#E7E5FA", "#DFEEE6" };
    string Accent
    {
        get {
            return Accents[page];
        }
    }
    string ActiveFill
    {
        get {
            return Fills[page];
        }
    }
    static readonly string[] SlotNames = { "清晨", "上午", "下午", "晚上" };
    static readonly string[] SlotTimes = { "00:00 – 08:59", "09:00 – 11:59", "12:00 – 17:59", "18:00 – 23:59" };
    static readonly string[] SlotTints = { "#FDE9EB", "#EAEAF1", "#E7EFFD", "#E1F3EE" };
    static int Slot(Entry t)
    {
        int minute = t.DisplayMinute();
        return minute < 540 ? 0 : minute < 720 ? 1 : minute < 1080 ? 2 : 3;
    }

    void OpenSection(int index)
    {
        if (index == 0)
            selected = DateTime.Today;
        if (index == 1)
            group = -1;
        if (index == 2 && page != 2)
            selected = DateTime.Today.AddDays(1);
        if (index == 3 && page != 3)
        {
            period = DateTime.Today;
            historyDay = null;
            historyLimit = 50;
        }
        Go(index);
    }
    void ApplyTheme()
    {
        homeRail.Visibility = page == 0 ? Visibility.Visible : Visibility.Collapsed;
        pageRail.Visibility = page == 0 ? Visibility.Collapsed : Visibility.Visible;
        pageRail.Children.Clear();
        bool journal = page == JournalPage;
        journalHost.Visibility = journal ? Visibility.Visible : Visibility.Collapsed;
        titles.Visibility = scroll.Visibility = journal ? Visibility.Collapsed : Visibility.Visible;
        input.Visibility = journal || (page == 3 && editing == null) ? Visibility.Collapsed : Visibility.Visible;
        var tops = new[] { "#F7EEE8", "#EDF2FC", "#DFE9F1", "#ECEBFB", "#F3F5EE" };
        sheet.Background = Fade(tops[page], "#F2F3F9");
        heading.Foreground = C(page == 3 ? "#39354F" : ink);
        if (page == 0)
            return;
        pageRail.Background = journal     ? Fade("#264C46", "#69947D")
                              : page == 2 ? Fade("#374352", "#DCE6F1")
                              : page == 1 ? Fade("#D8E2F7", "#EAEFFC")
                                          : Fade("#DEDCF6", "#F0F0F8");
    }
    static Grid Split(Panel parent, string label, int size = 31, string color = ink)
    {
        var g = At(parent, new Grid { Height = 47 });
        At(g, Txt(label, size, color, true));
        return g;
    }
    StackPanel RailBody()
    {
        var area =
            At(pageRail, new Viewbox { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.Both }, 12,
               32, 12, 64);
        var pack = Stack();
        pack.Width = 305;
        area.Child = pack;
        var footer = At(pageRail, new Grid { Height = 35 }, 22, 0, 22, 21);
        footer.VerticalAlignment = VerticalAlignment.Bottom;
        var link = At(footer, Btn(Label("phone", "微信提醒", "#404B63", 14), Settings, "Transparent", 100, 34));
        link.HorizontalAlignment = HorizontalAlignment.Left;
        Right(At(footer, Btn(Txt(page == 2 ? "回到今天" : "今日清单", 13, "#404B63"), delegate {
                     if (page == 2)
                         PickDay(DateTime.Today);
                     else
                         OpenSection(0);
                 }, "Transparent", 78, 34)));
        return pack;
    }
    void ChangeGroup(int value, DateTime now)
    {
        group = value;
        if (editing == null && !HasOpenEditor())
            ResetEditor();
        scroll.ScrollToTop();
        Draw(now);
    }
    // Each card selects a time range. The exposed band is a separate, keyboard-accessible button.
    void Routines(DateTime now, List<Entry> daily)
    {
        var p = RailBody();
        var top = Split(p, "每天");
        var reset = Btn(Txt("全部", 14, Accent, true), () => ChangeGroup(-1, DateTime.Now), "#ADFFFFFF", 60, 32,
                        "查看所有每日任务");
        Right(At(top, reset));
        var count = daily.Count(t => t.Finished(now));
        At(p, Txt("今天完成  " + count + "  /  " + daily.Count(t => t.Since() <= now.Date), 15, "#46536B"), 1, 9,
           0, 22);
        var deck = At(p, new Canvas { Width = 305, Height = 415 });
        var palette =
            new[] { new[] { "#F0ABAF", "#C05D69", "#9B3648" }, new[] { "#989AA1", "#4B4B55", "#312F38" },
                    new[] { "#92BBFA", "#436ED0", "#24499F" }, new[] { "#8DDBAF", "#43A775", "#187350" } };
        var symbols = new[] { "today", "clock", "repeat", "moon" };
        for (int j = 0; j < 4; j++)
        {
            int i = j;
            var tile = At(deck, Box(white, 23));
            Canvas.SetTop(tile, 84 * i);
            tile.Width = 305;
            tile.Height = 163;
            var colors = palette[i];
            var shine = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, .14) };
            double[] pos = { 0, .42, .73, .82, .91, 1 };
            string[] tones = { colors[0], colors[1], colors[2], colors[1], colors[2], colors[2] };
            for (int k = 0; k < pos.Length; k++)
                shine.GradientStops.Add(new GradientStop(C(tones[k]).Color, pos[k]));
            tile.Background = shine;
            tile.BorderBrush = C(group == i ? white : "#7AFFFFFF");
            tile.BorderThickness = new Thickness(group == i ? 2 : 1);
            Shadow(tile, 5, 14, .14);
            var cover = new Grid();
            tile.Child = cover;
            var band = new Grid { Width = 268, Height = 68 };
            var sign = At(band, Box("#30FFFFFF", 18));
            sign.Width = sign.Height = 36;
            sign.HorizontalAlignment = HorizontalAlignment.Left;
            sign.BorderBrush = C("#55FFFFFF");
            sign.BorderThickness = new Thickness(1);
            sign.Child = I(symbols[i], white, 21);
            var tag = At(band, Stack(), 47);
            tag.VerticalAlignment = VerticalAlignment.Center;
            At(tag, Txt(SlotNames[i], 17, white, true));
            At(tag, Txt(SlotTimes[i], 12, "#F5FFFFFF"), 0, 3);
            int n = daily.Count(t => Slot(t) == i);
            Right(At(band, Txt(n + " 项", 15, white, true), 0, 0, 4));
            var choose = At(cover, Btn(band, () => ChangeGroup(group == i ? -1 : i, DateTime.Now), "Transparent",
                                       double.NaN, i == 3 ? 158 : 81, SlotNames[i] + "任务"));
            choose.VerticalAlignment = VerticalAlignment.Top;
            choose.VerticalContentAlignment = VerticalAlignment.Top;
            choose.Padding = new Thickness(0, 6, 0, 0);
            if (i == 3)
            {
                var bottom = At(cover, Stack(true), 19, 0, 0, 19);
                bottom.IsHitTestVisible = false;
                bottom.VerticalAlignment = VerticalAlignment.Bottom;
                var t = daily.Where(x => !x.Finished(now) && x.Remind).OrderBy(x => x.Next(now)).FirstOrDefault();
                At(bottom, I("bell", white, 16));
                At(bottom,
                   Txt(t == null
                           ? "暂无待提醒的每日任务"
                           : "下次提醒   " + (t.Next(now).Date > now.Date ? t.Next(now).ToString("M/d ") : "") +
                                 t.Next(now).ToString("HH:mm"),
                       13, white),
                   7);
            }
        }
        var visible = daily.Where(t => group < 0 || Slot(t) == group).OrderBy(t => t.DisplayMinute()).ToList();
        heading.Text = group < 0 ? "每日任务" : SlotNames[group] + "任务";
        progress.Text = "已完成  " + visible.Count(t => t.Finished(now)) + " / " + visible.Count;
        foreach (var t in visible)
            Row(t, now, null);
        if (group >= 0 && visible.Count == 0)
            Center(At(rows, Txt("这段时间还没有每日任务", 15, muted), 0, 54));
    }
    void PickDay(DateTime day)
    {
        if (day.Year < 1900 || day.Year > 9998)
            return;
        selected = day.Date;
        Dismiss();
        if (editing == null && HasOpenEditor())
            draftDay.SelectedDate = selected;
        else
        {
            if (!KeepDraft())
                return;
            ResetEditor();
        }
        scroll.ScrollToTop();
        Draw(DateTime.Now);
    }
    static Border Frost()
    {
        var panel = Box(white, 26);
        panel.Background = Fade("#77F8FFFF", "#9DE5F2FC");
        panel.BorderBrush = Fade("#F5FFFFFF", "#66FFFFFF");
        panel.BorderThickness = new Thickness(1.6);
        Shadow(panel, 9, 24, .10);
        return panel;
    }
    static void Light(Grid p, double x, double y, double w, double h, string shade)
    {
        var brush = new RadialGradientBrush(C(shade).Color, Colors.Transparent);
        var glow = At(p, new Ellipse { Width = w, Height = h, Fill = brush, IsHitTestVisible = false }, x, y);
        glow.HorizontalAlignment = HorizontalAlignment.Left;
        glow.VerticalAlignment = VerticalAlignment.Top;
    }
    void Planner(DateTime now)
    {
        Light(pageRail, -50, 35, 320, 290, "#4DCEDCEA");
        Light(pageRail, 140, 95, 265, 340, "#775A738A");
        Light(pageRail, 20, 275, 340, 240, "#66FFFFFF");
        var p = RailBody();
        var month = new DateTime(selected.Year, selected.Month, 1);
        var top = Split(p, month.ToString("M月"), 34, white);
        var controls = At(top, Stack(true));
        Right(controls);
        At(controls, Glass("left", () => PickDay(month.AddMonths(-1)), "上个月"));
        At(controls, Glass("right", () => PickDay(month.AddMonths(1)), "下个月"), 9);
        At(p, Txt(month.ToString("yyyy 年") + "    ·    任务日历", 14, "#F4F8FF"), 1, 6, 0, 23);
        var glass = At(p, Frost());
        glass.Height = 344;
        var pane = new Grid();
        glass.Child = pane;
        // Fine reflected lines under the date keys.
        var texture = At(pane, new Viewbox { Stretch = Stretch.Fill, IsHitTestVisible = false });
        var art = new Canvas { Width = 300, Height = 340 };
        texture.Child = art;
        At(art, new Path {
            Stroke = C("#50FFFFFF"), StrokeThickness = 1.4,
            Data = Geometry.Parse(
                "M0 72 Q83 38 124 76 T300 44 M0 155 Q42 119 97 148 T196 162 T300 105 M0 230 Q90 186 167 234 " +
                "T300 220 M0 290 Q87 260 152 280 T300 275 M49 0 Q151 100 109 182 T86 340 M150 0 Q236 89 186 184 " +
                "T206 340 M250 0 Q208 94 265 130 T265 340 M0 115 Q60 182 42 211 T40 340")
        });
        var cal = At(pane, new Grid(), 8, 12, 8, 12);
        for (int j = 0; j < 7; j++)
            cal.ColumnDefinitions.Add(new ColumnDefinition());
        cal.RowDefinitions.Add(new RowDefinition { Height = new GridLength(30) });
        int first = ((int)month.DayOfWeek + 6) % 7;
        int days = DateTime.DaysInMonth(month.Year, month.Month);
        int weeks = Math.Max(5, (first + days + 6) / 7);
        for (int i = 0; i < weeks; i++)
            cal.RowDefinitions.Add(new RowDefinition());
        for (int j = 0; j < 7; j++)
        {
            var dow = At(cal, Txt("一二三四五六日" [j].ToString(), 12, "#38495B", true));
            Center(dow);
            Grid.SetColumn(dow, j);
        }
        for (int j = 0; j < days; j++)
        {
            var day = month.AddDays(j);
            var n = book.Items.Count(t => OnDate(t, day, now));
            bool hit = day == selected;
            var cell = At(cal, Box(hit ? "#D9FFFFFF" : n > 0 ? "#70FFFFFF" : "Transparent", 12), 1.5, 2, 1.5, 2);
            Grid.SetColumn(cell, (first + j) % 7);
            Grid.SetRow(cell, 1 + (first + j) / 7);
            if (hit)
            {
                cell.BorderBrush = C(white);
                cell.BorderThickness = new Thickness(2);
                Shadow(cell, 3, 9, .14);
            }
            var label = Stack();
            Center(At(label, Number(day.Day.ToString(), 16, day == now.Date ? "#B53031" : "#192B3D")));
            Center(At(label, Txt(n == 0 ? " " : n + "项", 10, "#34485D")));
            var pick = Btn(label, () => PickDay(day), "Transparent", double.NaN, double.NaN,
                           day.ToString("M月d日") + " · " + n + " 项计划");
            cell.Child = pick;
            if (hit)
            {
                var dot = At(cal, Box("#C95442", 2), 0, 0, 0, 0);
                dot.Width = 18;
                dot.Height = 3;
                dot.VerticalAlignment = VerticalAlignment.Bottom;
                dot.IsHitTestVisible = false;
                Grid.SetColumn(dot, (first + j) % 7);
                Grid.SetRow(dot, 1 + (first + j) / 7);
            }
        }
        var foot = At(p, new Grid(), 0, 21);
        At(foot, Txt("日期下方为计划数", 13, "#35475C"));
        var next = book.Items.Where(t => t.Since() > selected).OrderBy(t => t.Since()).FirstOrDefault();
        if (next != null)
            Right(At(foot, Btn(Txt("下一项  " + next.Since().ToString("M/d") + "  ›", 13, Accent, true),
                               () => PickDay(next.Since()), "#99FFFFFF", 123, 35)));
        var tasks = book.Items.Where(t => ForDate(t, now)).OrderBy(t => t.DisplayMinute()).ToList();
        heading.Text = selected.ToString("M月d日  ddd", zh);
        progress.Text = tasks.Count + " 项计划";
        foreach (var task in tasks)
            Row(task, now, null);
    }

    void SetPeriod(DateTime target, bool year)
    {
        if (target.Year < 1900 || target.Year > 9998)
            return;
        annual = year;
        historyDay = null;
        historyLimit = 50;
        period = target;
        scroll.ScrollToTop();
        Draw(DateTime.Now);
    }
    void CompletedStep(JournalPlan owner, PlanTask step, DateTime day)
    {
        Action open = delegate
        {
            OpenSection(JournalPage);
            if (page == JournalPage) ShowPlan(owner, day);
        };
        Action edit = delegate
        {
            OpenSection(JournalPage);
            if (page != JournalPage) return;
            owner.PendingEdit = step;
            owner.PendingTask = step.Title;
            ShowPlan(owner, day, true);
            journalTool.Focus();
            journalTool.SelectAll();
        };
        Border stub;
        var card = TicketRow("#F1EFFF", true, delegate
        {
            string old = step.Done;
            if (ChangePlans(() => step.Done = "", () => step.Done = old))
                Draw(DateTime.Now);
        }, true, out stub);
        card.ContextMenu = EditMenu(edit, () => RemovePlanTask(owner, step), () => owner.Tasks.Contains(step));
        var col = At(card, Stack(), 58, 0, 124);
        col.VerticalAlignment = VerticalAlignment.Center;
        var name = Txt(step.Title, 16, muted, true);
        name.TextDecorations = TextDecorations.Strikethrough;
        name.ToolTip = step.Title;
        At(col, Btn(name, open, "Transparent", double.NaN, double.NaN, "查看当天手记"))
            .HorizontalAlignment = HorizontalAlignment.Left;
        var detail = At(col, new Grid(), 0, 6);
        At(detail, I("journal", "#39715D", 16)).HorizontalAlignment = HorizontalAlignment.Left;
        At(detail, Txt(owner.Title, 12.5, "#39715D"), 22).ToolTip = owner.Title;
        stub.Child = Txt("已完成", 14, Accent, true);
        Center((FrameworkElement)stub.Child);
    }

    // Derive history directly from each source so old records, edits and undo stay in sync.
    class Completion
    {
        public DateTime Day;
        public Entry Task;
        public JournalPlan Owner;
        public PlanTask Step;
    }
    IEnumerable<Completion> Completions()
    {
        foreach (var t in book.Items)
            foreach (var key in t.Done)
                yield return new Completion { Task = t, Day = DateTime.ParseExact(key, "yyyy-MM-dd", CultureInfo.InvariantCulture) };
        if (!LoadPlans()) yield break;
        foreach (var owner in plans)
            foreach (var step in owner.Tasks.Where(s => s.Done != ""))
                yield return new Completion { Owner = owner, Step = step,
                    Day = DateTime.ParseExact(step.Done, "yyyy-MM-dd", CultureInfo.InvariantCulture) };
    }
    void History(DateTime now)
    {
        var start = new DateTime(period.Year, annual ? 1 : period.Month, 1);
        var end = start.AddMonths(annual ? 12 : 1);
        var data = Completions().Where(x => x.Day >= start && x.Day < end)
                                .OrderByDescending(x => x.Day).ToList();
        int count = data.Count;
        string label = annual ? start.ToString("yyyy年") : start.ToString("yyyy年M月");
        var p = RailBody();
        var top = Split(p, "完成记录", 27, "#36364E");
        var toggle = At(top, Box("#90FFFFFF", 25));
        Right(toggle);
        toggle.Padding = new Thickness(4);
        var segments = Stack(true);
        toggle.Child = segments;
        for (int i = 0; i < 2; i++)
        {
            bool year = i == 1;
            var piece = Box(annual == year ? white : "Transparent", 16);
            piece.Height = 31;
            piece.Width = 49;
            piece.Child = Txt(year ? "年" : "月", 14, annual == year ? ink : muted, true);
            Center((FrameworkElement)piece.Child);
            At(segments,
               Btn(piece, () => SetPeriod(period, year), "Transparent", 49, 31, year ? "按年查看" : "按月查看"));
        }
        var range = At(p, new Grid(), 0, 11, 0, 13);
        Center(At(range, Btn(Txt(label, 17, "#39384C", true), () => SetPeriod(DateTime.Today, annual),
                             "Transparent", 170, 36, "回到本期")));
        At(range, Btn(I("left", "#49475C", 20), () => SetPeriod(start.AddMonths(annual ? -12 : -1), annual),
                      "Transparent", 36, 36, annual ? "上一年" : "上月"))
            .HorizontalAlignment = HorizontalAlignment.Left;
        Right(At(range, Btn(I("right", "#49475C", 20), () => SetPeriod(start.AddMonths(annual ? 12 : 1), annual),
                            "Transparent", 36, 36, annual ? "下一年" : "下月")));
        var box = At(p, Box(white, 21));
        box.Padding = new Thickness(20, 19, 20, 22);
        Shadow(box, 4, 13, .04);
        var info = Stack();
        box.Child = info;
        At(info, Txt(annual ? "全年完成" : "全月完成", 14, muted));
        var totals = At(info, new Grid());
        var total = At(totals, Stack(true));
        At(total, Number(count.ToString(), 42, "#252431"));
        At(total, Txt("项", 15, muted), 7, 15);
        var metrics = At(info, new Grid(), 0, 13);
        int repeats = data.Count(z => z.Task != null && z.Task.Daily);
        int steps = data.Count(z => z.Step != null);
        int days = data.Select(z => z.Day).Distinct().Count();
        Right(At(totals, Txt("记录 " + days + " 天", 13, muted), 0, 15));
        string[] labels = { "每日任务", "单次任务", "计划任务" };
        int[] values = { repeats, count - repeats - steps, steps };
        for (int i = 0; i < 3; i++)
        {
            metrics.ColumnDefinitions.Add(new ColumnDefinition());
            var col = At(metrics, Stack());
            Grid.SetColumn(col, i);
            At(col, Txt(labels[i], 12, muted));
            At(col, Number(values[i].ToString(), 20, i == 0 ? "#308260" : ink), 0, 4);
        }
        var card = At(p, Box(white, 21), 0, 14);
        card.Padding = new Thickness(19, 17, 19, 17);
        Shadow(card, 4, 13, .04);
        var chart = Stack();
        card.Child = chart;
        var title = At(chart, new Grid());
        At(title, Txt(annual ? "每月完成" : "每天完成", 16, ink, true));
        int n = annual ? 12 : (end - start).Days;
        var valuesByDate = new int[n];
        foreach (var item in data)
            valuesByDate[(annual ? item.Day.Month : item.Day.Day) - 1]++;
        int max = valuesByDate.Max();
        Right(At(title, Txt("最多  " + max + " 项", 13, Accent, true)));
        var graph = At(chart, new Grid { Height = 103 }, 0, 18);
        for (int j = 0; j < n; j++)
        {
            int index = j;
            graph.ColumnDefinitions.Add(new ColumnDefinition());
            int value = valuesByDate[j];
            var bar = At(graph,
                         Box(!annual && historyDay == start.AddDays(index) ? "#34308F"
                             : value == 0     ? "#ECECF5"
                             : value == max ? "#5654C6"
                                            : "#ACAEEF",
                             3),
                         1.5, 0, 1.5, 0);
            Grid.SetColumn(bar, j);
            bar.VerticalAlignment = VerticalAlignment.Bottom;
            bar.Height = value == 0 ? 3 : Math.Max(6, value * 98.0 / max);
            var target = annual ? start.AddMonths(index) : start.AddDays(index);
            var drill = At(graph, Btn(null,
                                      delegate {
                                          if (annual)
                                              SetPeriod(target, false);
                                          else if (value == 0)
                                          {
                                              selected = target;
                                              Go(0);
                                          }
                                          else
                                          {
                                              historyDay = historyDay == target ? (DateTime?)null : target;
                                              historyLimit = 50;
                                              scroll.ScrollToTop();
                                              Draw(DateTime.Now);
                                          }
                                      },
                                      "Transparent", double.NaN, double.NaN,
                                      target.ToString(annual ? "M月" : "M月d日") + "完成 " + value + " 项"));
            Grid.SetColumn(drill, j);
        }
        var axis = At(chart, new Grid(), 0, 7);
        At(axis, Txt(annual ? "1月" : "1日", 11, muted));
        Center(At(axis, Txt(annual ? "6月" : "15日", 11, muted)));
        Right(At(axis, Txt(annual ? "12月" : n + "日", 11, muted)));
        heading.Text = "已完成";
        progress.Text = label + "   ·   " + count + " 条";
        if (plans == null)
            At(rows, Txt("手记暂时无法读取，仅显示清单任务。", 13, red), 12, 0, 0, 10);
        if (historyDay.HasValue)
        {
            var target = historyDay.Value;
            data = data.Where(x => x.Day == target).ToList();
            progress.Text = target.ToString("M月d日") + "   ·   " + data.Count + " 条";
            var links = At(rows, new Grid(), 10, 0, 20, 5);
            At(links, Btn("返回全月", () => SetPeriod(period, false), white, 86, 32, "返回全月"))
                .HorizontalAlignment = HorizontalAlignment.Left;
            Right(At(links, Btn("打开当天清单", () => { selected = target; Go(0); }, white, 110, 32, "打开当天清单")));
            if (data.Count == 0) At(rows, Txt("这天没有完成记录", 14, muted), 12, 12);
        }
        DateTime last = DateTime.MinValue;
        foreach (var x in data.Take(historyLimit))
        {
            if (last != x.Day)
            {
                last = x.Day;
                At(rows, Txt(last == now.Date ? "今天" : last.ToString("M月d日   ddd", zh), 14, "#595671", true),
                   11, 9, 0, 10);
            }
            if (x.Step != null) CompletedStep(x.Owner, x.Step, x.Day);
            else Row(x.Task, now, Entry.Day(x.Day));
        }
        if (data.Count > historyLimit)
        {
            var more = At(rows, Btn(Txt("加载更早的记录", 14, Accent, true), delegate {
                              double pos = scroll.VerticalOffset;
                              historyLimit += 50;
                              Draw(DateTime.Now);
                              scroll.ScrollToVerticalOffset(pos);
                          }, "#C0FFFFFF", 180, 39), 0, 5, 0, 12);
            Center(more);
        }
    }
}
