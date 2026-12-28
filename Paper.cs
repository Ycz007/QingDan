using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Linq;

partial class Main
{
    static LinearGradientBrush Fade(string a, string b)
    {
        return new LinearGradientBrush(C(a).Color, C(b).Color, new Point(.35, 0), new Point(.62, 1));
    }
    static void Shadow(UIElement e, double depth, double blur, double opacity)
    {
        e.Effect = new DropShadowEffect { Direction = 275, ShadowDepth = depth, BlurRadius = blur,
                                          Opacity = opacity, Color = C("#4F3127").Color };
    }
    static TextBlock Number(string s, double size, string color = ink)
    {
        var t = Txt(s, size, color, true);
        t.FontFamily = new FontFamily("Segoe UI");
        return t;
    }
    static Button Glass(string icon, Action click, string hint)
    {
        var dot = Box("#20FFFFFF", 18);
        dot.Width = dot.Height = 35;
        dot.BorderBrush = C("#66FFFFFF");
        dot.BorderThickness = new Thickness(1);
        dot.Child = I(icon, white, 18);
        return Btn(dot, click, "Transparent", 36, 36, hint);
    }
    static Image ClockArt()
    {
        var group = new DrawingGroup();
        using (var g = group.Open())
        {
            g.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 96, 96));
            g.PushTransform(new RotateTransform(-9, 48, 48));
            var steel = Fade("#78756F", "#393434");
            var leg = new Pen(steel, 5) { EndLineCap = PenLineCap.Round };
            g.DrawLine(leg, new Point(27, 71), new Point(21, 84));
            g.DrawLine(leg, new Point(69, 71), new Point(75, 84));
            g.DrawLine(leg, new Point(48, 19), new Point(48, 11));
            g.DrawLine(new Pen(steel, 5) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round },
                       new Point(43, 10), new Point(53, 10));
            foreach (bool flip in new[] { false, true })
            {
                if (flip)
                    g.PushTransform(new MatrixTransform(-1, 0, 0, 1, 96, 0));
                g.DrawLine(new Pen(steel, 4), new Point(19, 21), new Point(30, 32));
                g.DrawGeometry(Fade("#FFA678", "#BF4F24"), new Pen(C("#B95424"), 1.2),
                               Geometry.Parse("M7,33 C-1,17 21,0 34,12 Q37,14 34,17 L12,34 Q9,36 7,33Z"));
                g.DrawGeometry(null, new Pen(C("#FFCF9F"), 2.2) { EndLineCap = PenLineCap.Round },
                               Geometry.Parse("M9,25 Q10,17 20,13"));
                if (flip)
                    g.Pop();
            }
            g.DrawEllipse(Fade("#EC793B", "#AE4426"), null, new Point(48, 51), 35, 35);
            g.DrawEllipse(Fade("#FFBD85", "#E96631"), null, new Point(48, 49), 35, 34);
            g.DrawEllipse(Fade("#FFF2D9", "#FFFFFC"), new Pen(C("#B95323"), 1.4), new Point(48, 49), 28, 28);
            for (int i = 0; i < 12; i++)
            {
                g.PushTransform(new RotateTransform(30 * i, 48, 49));
                g.DrawLine(new Pen(C("#8A7662"), i % 3 == 0 ? 2.4 : 1.4), new Point(48, 25),
                           new Point(48, i % 3 == 0 ? 29 : 27));
                g.Pop();
            }
            g.DrawGeometry(null,
                           new Pen(C("#41352E"), 4.3) { LineJoin = PenLineJoin.Round,
                                                        StartLineCap = PenLineCap.Round,
                                                        EndLineCap = PenLineCap.Round },
                           Geometry.Parse("M36,40 L48,49 61,36"));
            g.DrawLine(new Pen(C("#DD5632"), 2), new Point(48, 49), new Point(54, 69));
            g.DrawEllipse(C("#CC4823"), null, new Point(48, 49), 3, 3);
            g.Pop();
        }
        var img = new Image { Source = new DrawingImage(group), Width = 72, Height = 72 };
        Shadow(img, 3, 5, .19);
        return img;
    }
    static Path Ticket(string a, string b)
    {
        var t =
            new Path { Data = Geometry.Parse("M29,0 H181 Q210,0 210,29 V182 A11,11 0 0 0 210,204 V277 Q210,306 " +
                                             "181,306 H29 Q0,306 0,277 V204 A11,11 0 0 0 0,182 V29 Q0,0 29,0Z"),
                       Fill = Fade(a, b) };
        Shadow(t, 6, 14, .15);
        return t;
    }
    Grid ticketFace = new Grid { Width = 210, Height = 306 };
    Canvas ruler = new Canvas { Width = 360, Height = 82 };
    TextBlock dayCaption = Txt("今天", 36, white, true), dayInfo = Txt("", 15, "#FFF4ED");
    DateTime selected = DateTime.Today;
    void Flip(int delta)
    {
        selected = delta == 0 ? DateTime.Today : selected.AddDays(delta);
        Go(0);
    }
    void MakePaper(Grid rail)
    {
        var header = At(rail, new Grid(), 29, 45, 24, 0);
        header.Height = 80;
        header.VerticalAlignment = VerticalAlignment.Top;
        var date = At(header, Stack());
        At(date, dayCaption);
        At(date, dayInfo, 1, 5);
        var arrows = At(header, Stack(true));
        Right(arrows);
        At(arrows, Glass("left", () => Flip(-1), "前一天"));
        At(arrows, Glass("right", () => Flip(1), "后一天"), 8);
        var content = At(rail, new Viewbox { Stretch = Stretch.Uniform }, 11, 119, 11, 93);
        var deck = new Canvas { Width = 374, Height = 460 };
        content.Child = deck;
        string[] sheets = { "#EDC0AC", "#F5D9B8", "#CDD6F2", "#C2E0E7", "#EAD8C7" };
        for (int i = 0; i < 5; i++)
        {
            foreach (int side in new[] { -1, 1 })
            {
                var paper = At(deck, Ticket(sheets[i], sheets[i]));
                Canvas.SetLeft(paper, 82 + side * (19 - i * 3.5));
                Canvas.SetTop(paper, 48 - 5 * i);
                paper.RenderTransform = new RotateTransform(side * (12.6 - i * 2.15), 105, 265);
            }
        }
        var pointer = At(deck, Box("#D35535", 1));
        pointer.Width = 3;
        pointer.Height = 81;
        Canvas.SetLeft(pointer, 185.5);
        Canvas.SetTop(pointer, 328);
        var face = At(deck, new Grid { Width = 210, Height = 306 });
        Canvas.SetLeft(face, 82);
        Canvas.SetTop(face, 22);
        At(face, Ticket("#FFFCF9", "#FBF7F4"));
        At(face, ticketFace);
        var dashed = At(face, new Line { X1 = 18, X2 = 192, Y1 = 193, Y2 = 193, Stroke = C("#D0C3BA"),
                                         StrokeThickness = 1.1, StrokeDashArray = new DoubleCollection { 5, 5 } });
        dashed.IsHitTestVisible = false;
        At(deck, ruler);
        Canvas.SetLeft(ruler, 7);
        Canvas.SetTop(ruler, 373);
        for (int i = -17; i <= 17; i++)
        {
            int k = i;
            var l = At(ruler, Box(k == 0 ? "#DA5536" : k % 4 == 0 ? "#C0FFF9F1" : "#65FFF9F1", .6));
            l.Width = k == 0 ? 3 : 1.35;
            l.Height = k == 0 ? 28 : k % 4 == 0 ? 22 : 10;
            Canvas.SetTop(l, 5);
            Canvas.SetLeft(l, 180 + k * 11 - l.Width / 2);
        }
        for (int i = -3; i <= 3; i++)
        {
            int offset = i;
            var b = At(ruler, Btn("",
                                  () =>
                                  {
                                      if (offset != 0)
                                          Flip(offset);
                                  },
                                  "Transparent", 42, 43));
            Canvas.SetTop(b, 32);
            Canvas.SetLeft(b, 159 + i * 44);
        }
        deck.MouseWheel += delegate(object o, MouseWheelEventArgs e)
        {
            Flip(e.Delta > 0 ? -1 : 1);
            e.Handled = true;
        };
        var setup = At(rail, new Grid(), 27, 0, 27, 24);
        setup.VerticalAlignment = VerticalAlignment.Bottom;
        var phone = Stack(true);
        At(phone, I("phone", white, 18), 0, 0, 6);
        At(phone, Txt("微信提醒", 14, white));
        At(phone, phoneStatus, 8);
        var link = At(setup, Btn(phone, Settings, "Transparent", double.NaN, 35, "设置微信提醒"));
        link.HorizontalAlignment = HorizontalAlignment.Left;
        Right(At(setup, Btn(Txt("回到今天", 13, white), () => Flip(0), "Transparent", 72, 34)));
    }
    Entry spot;
    void PaintPaper(DateTime now)
    {
        int gap = (selected - now.Date).Days;
        dayCaption.Text = gap == 0 ? "今天" : gap == 1 ? "明天" : gap == -1 ? "昨天" : selected.ToString("M月d日");
        dayInfo.Text = selected.ToString("ddd  ·  M月d日", zh);
        foreach (var b in ruler.Children.OfType<Button>())
        {
            int offset = (int)Math.Round((Canvas.GetLeft(b) - 159) / 44);
            var d = selected.AddDays(offset);
            b.Content = offset == 0 ? Number(d.Day.ToString(), 23, white) : Txt(d.Day.ToString(), 17, "#EFFFF7F3");
            b.ToolTip = d.ToString("M月d日 dddd", zh);
        }
        var list = book.Items.Where(t => ForDate(t, now)).ToList();
        var focus = gap == 0 ? now : selected;
        spot = list.Where(t => !IsDone(t, now))
                   .OrderBy(t => t.Remind ? t.Next(gap == 0 ? now : selected.AddMinutes(t.DisplayMinute()))
                                          : DateTime.MaxValue)
                   .ThenBy(t => t.DisplayMinute())
                   .FirstOrDefault();
        if (spot != null && gap != 0)
            focus = selected.AddMinutes(spot.DisplayMinute());
        ticketFace.Children.Clear();
        ticketFace.Background = spot == null ? null : Brushes.Transparent;
        ticketFace.ContextMenu = spot == null ? null : TaskMenu(spot);
        var stack = At(ticketFace, Stack());
        stack.VerticalAlignment = VerticalAlignment.Top;
        if (spot == null)
            Center(At(stack, Btn(I(list.Count > 0 ? "done" : "add", blue, 55), delegate {
                          Dismiss();
                          BeginAdd();
                      }, "Transparent", 55, 55, "新建任务"), 0, 36, 0, 17));
        else
            Center(At(stack, ClockArt(), 0, 24, 0, 12));
        var title = Txt(spot == null ? (list.Count > 0 ? "全部完成" : "还没有任务") : spot.Title, 19, ink, true);
        Action openTicket = delegate
        {
            Dismiss();
            if (spot == null)
                BeginAdd();
            else
                Edit(spot);
        };
        Center(At(
            stack,
            Btn(title, openTicket, "Transparent", double.NaN, double.NaN, spot == null ? "新建任务" : "编辑任务"),
            14, 8, 14, 0));
        title.TextAlignment = TextAlignment.Center;
        title.ToolTip = title.Text;
        string detail = spot == null
                            ? selected.ToString("M月d日  ddd", zh)
                            : spot.FixedDaily ? "每天 · 全天"
                            : (spot.Daily ? "每天 " : "") + spot.Begins(focus).ToString("HH:mm") + " 开始";
        Center(At(stack, Txt(detail, 14, muted), 0, 9));
        var foot = At(ticketFace, Stack(), 0, 201);
        bool ring = spot != null && spot.Remind && gap >= 0;
        var num = ring ? spot.Next(focus).ToString("HH:mm") : list.Count(t => IsDone(t, now)) + " / " + list.Count;
        if (ring)
            Center(At(foot,
                      Btn(Number(num, 39), openTicket, "Transparent", double.NaN, double.NaN,
                          spot.FixedDaily ? "修改提醒时间" : "修改提醒间隔"), 0,
                      2));
        else
            Center(At(foot, Number(num, 39), 0, 2));
        Center(At(foot,
                  Txt(ring             ? (spot.Next(focus).Date > focus.Date ? "次日提醒" : "下次提醒")
                      : list.Count > 0 ? "已完成"
                                       : "写一件事",
                      15, muted),
                  0, 2));
    }
}
