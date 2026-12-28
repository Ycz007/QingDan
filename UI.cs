using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Automation;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;

partial class Main : Window
{
    const string blue = "#965237", ink = "#221F23", muted = "#716C70", fog = "#F6F1EE", line = "#E6DFD9",
                 white = "#FFFFFF", red = "#BB4438";
    static SolidColorBrush C(string s)
    {
        var c = (SolidColorBrush) new BrushConverter().ConvertFromString(s);
        c.Freeze();
        return c;
    }
    static T At<T>(Panel p, T child, double l = 0, double t = 0, double r = 0, double b = 0)
        where T : FrameworkElement
    {
        if (p != null)
            p.Children.Add(child);
        child.Margin = new Thickness(l, t, r, b);
        return child;
    }
    static StackPanel Stack(bool row = false)
    {
        return new StackPanel { Orientation = row ? Orientation.Horizontal : Orientation.Vertical };
    }
    static TextBlock Txt(string text, double size = 14, string color = ink, bool bold = false)
    {
        return new TextBlock { Text = text,
                               FontSize = size,
                               Foreground = C(color),
                               FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
                               VerticalAlignment = VerticalAlignment.Center,
                               TextTrimming = TextTrimming.CharacterEllipsis };
    }
    static void Right(FrameworkElement e)
    {
        e.HorizontalAlignment = HorizontalAlignment.Right;
        e.VerticalAlignment = VerticalAlignment.Center;
    }
    static void Center(FrameworkElement e)
    {
        e.HorizontalAlignment = HorizontalAlignment.Center;
        e.VerticalAlignment = VerticalAlignment.Center;
    }
    static Border Box(string color, double rad = 8)
    {
        return new Border { Background = C(color), CornerRadius = new CornerRadius(rad) };
    }
    static Button Btn(object content, Action click, string bg = "Transparent", double w = double.NaN,
                      double h = 36, string tip = null)
    {
        var b = new Button { Content = content, Height = h, Width = w, Background = C(bg),
                             Padding = new Thickness(0) };
        b.Click += delegate
        {
            click();
        };
        if (tip != null)
        {
            b.ToolTip = tip;
            AutomationProperties.SetName(b, tip);
        }
        return b;
    }
    static Button Primary(string label, Action act, double width = 106)
    {
        return Btn(Txt(label, 14, white, true), act, blue, width, 38);
    }
    static readonly Dictionary<string, string> glyph = new Dictionary<string, string> {
        { "moon", "M20,15 A9,9 0 0 1 9,4 A9,9 0 1 0 20,15 Z" },
        { "left", "M15,6 L9,12 L15,18" },
        { "list", "M9,5 H21 M9,12 H21 M9,19 H21 M3,4 H5 V6 H3 Z M3,11 H5 V13 H3 Z M3,18 H5 V20 H3 Z" },
        { "today", "M12,2 V4 M12,20 V22 M2,12 H4 M20,12 H22 M5,5 L6.5,6.5 M17.5,17.5 L19,19 M5,19 L6.5,17.5 " +
                       "M17.5,6.5 L19,5 M17,12 A5,5 0 1 0 7,12 A5,5 0 1 0 17,12" },
        { "repeat", "M4,11 V9 Q4,6 7,6 H20 L16,2 M20,13 V15 Q20,18 17,18 H4 L8,22 M16,10 L20,6 M8,14 L4,18" },
        { "done", "M21,12 A9,9 0 1 1 12,3 Q14,3 15,3.5 M8,11 L11.5,14.5 20,5.5" },
        { "calendar", "M5,5 H19 Q21,5 21,7 V19 Q21,21 19,21 H5 Q3,21 3,19 V7 Q3,5 5,5 Z M3,10 H21 M8,3 V7 M16,3 " +
                          "V7 M8,15 H11" },
        { "clock", "M21,12 A9,9 0 1 1 3,12 A9,9 0 1 1 21,12 M12,7 V12 L15,14" },
        { "bell", "M5,11 C5,1 19,1 19,11 L19,13 Q19,15 21,17 H3 Q5,15 5,13 Z M10,20 Q12,23 14,20 M12,2 V3" },
        { "edit", "M4,16 L16,4 Q17,3 18,4 L20,6 Q21,7 20,8 L8,20 L3,21 Z M14,6 L18,10" },
        { "journal", "M6,3 H18 Q20,3 20,5 V19 Q20,21 18,21 H6 Q4,21 4,19 V5 Q4,3 6,3 Z M8,3 V21 M12,8 H16 M12,12 H15" },
        { "check", "M5,12 L10,17 L19,7" },
        { "add", "M12,4 V20 M4,12 H20" },
        { "off", "M3,3 L21,21 M5,8 L5,13 Q5,15 3,17 H17 M19,13 V10 C19,5 14,2 9,4 M10,20 Q12,23 14,20" },
        { "note", "M4,3 H20 V15 L14,21 H4 Z M14,21 V15 H20 M8,8 H16 M8,12 H13" },
        { "close", "M6,6 L18,18 M6,18 L18,6" },
        { "min", "M5,12 H19" },
        { "max", "M5,5 H19 V19 H5 Z" },
        { "desktop", "M4,4 H20 Q22,4 22,6 V16 Q22,17 20,17 H4 Q2,17 2,16 V6 Q2,4 4,4 Z M12,17 V21 M8,21 H16" },
        { "pin", "M6,3 H18 M8,3 L7.5,10.5 L4.5,14 V15.5 H19.5 V14 L16.5,10.5 L16,3 M12,15.5 V22" },
        { "bookmark", "M5,5 Q5,3 7,3 H17 Q19,3 19,5 V21 L12,16 5,21 Z" },
        { "copy", "M9,8 H19 Q21,8 21,10 V19 Q21,21 19,21 H9 Q7,21 7,19 V10 Q7,8 9,8 Z M16,5 V4 Q16,2 14,2 H5 Q3,2 3,4 V14 Q3,16 5,16" },
        { "key", "M10,13 A5.5,5.5 0 1 1 12,15 L6,21 H3 V18 L10,11 M16,8 H16.1" },
        { "eye", "M2,12 Q12,-3 22,12 Q12,27 2,12 Z M15,12 A3,3 0 1 1 9,12 A3,3 0 1 1 15,12" },
        { "link", "M10,14 L14,10 M9,8 L12,5 C17,0 24,7 19,12 L16,15 M15,16 L12,19 C7,24 0,17 5,12 L8,9" },
        { "open", "M13,4 H20 V11 M20,4 L10,14 M9,5 H6 Q4,5 4,7 V18 Q4,20 6,20 H17 Q19,20 19,18 V15" },
        { "search", "M17,10 A7,7 0 1 1 3,10 A7,7 0 1 1 17,10 M15,15 L21,21" },
        { "phone", "M7,2 H17 Q19,2 19,4 V20 Q19,22 17,22 H7 Q5,22 5,20 V4 Q5,2 7,2 Z M11,18 H13" },
        { "right", "M9,6 L15,12 L9,18" },
        { "trash", "M3,6 H21 M6,6 L7,21 H17 L18,6 M9,6 V3 H15 V6 M10,10 V17 M14,10 V17" }
    };
    static Viewbox I(string key, string color = muted, double size = 20)
    {
        var canvas = new Canvas { Width = 24, Height = 24 };
        canvas.Children.Add(new Path { Data = Geometry.Parse(glyph[key]), Stroke = C(color),
                                       StrokeThickness = key == "check" ? 3 : 1.8,
                                       StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                                       StrokeLineJoin = PenLineJoin.Round });
        return new Viewbox { Child = canvas, Width = size, Height = size,
                             VerticalAlignment = VerticalAlignment.Center };
    }
    static StackPanel Label(string icon, string text, string color, double size = 14)
    {
        var row = Stack(true);
        At(row, I(icon, color, size + 4), 0, 0, 8);
        At(row, Txt(text, size, color));
        return row;
    }
    static void Shape(DrawingContext g, string color, string figure)
    {
        g.DrawGeometry(C(color), null, Geometry.Parse(figure));
    }
    static DrawingImage Logo()
    {
        var d = new DrawingGroup();
        using (var g = d.Open())
        {
            g.DrawRoundedRectangle(Fade("#BD805D", "#82503C"), null, new Rect(0, 0, 64, 64), 16, 16);
            g.PushTransform(new RotateTransform(-13, 32, 32));
            g.DrawRoundedRectangle(C("#F1D5C4"), null, new Rect(12, 14, 35, 40), 6, 6);
            g.Pop();
            g.DrawRoundedRectangle(C(white), null, new Rect(18, 10, 34, 43), 7, 7);
            g.DrawGeometry(null,
                           new Pen(C("#8C5138"), 3.7) { StartLineCap = PenLineCap.Round,
                                                        EndLineCap = PenLineCap.Round,
                                                        LineJoin = PenLineJoin.Round },
                           Geometry.Parse("M26,30 L32,36 44,23"));
            g.DrawLine(new Pen(C("#DABFAD"), 1.5) { DashStyle = DashStyles.Dash }, new Point(21, 43),
                       new Point(49, 43));
        }
        return new DrawingImage(d);
    }
    static void Styles()
    {
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Style.xaml"))
            Application.Current.Resources = (ResourceDictionary)XamlReader.Load(s);
    }
}

partial class Main
{
    TextBlock Info(Panel p, string s, int gap = 10, string color = muted)
    {
        var t = At(p, Txt(s, 13, color), 0, gap);
        t.TextWrapping = TextWrapping.Wrap;
        t.LineHeight = 21;
        return t;
    }
    static CheckBox Choice(Panel p, string s, bool on)
    {
        var c = At(p,
                   new CheckBox { Content = Txt(s, 14, ink), IsChecked = on,
                                  VerticalContentAlignment = VerticalAlignment.Center, Cursor = Cursors.Hand },
                   0, 17);
        return c;
    }
    ContextMenu TaskMenu(Entry task)
    {
        return EditMenu(() => Edit(task), () => AskDelete(task), () => book.Items.Contains(task));
    }
    ContextMenu EditMenu(Action onEdit, Action onDelete, Func<bool> valid)
    {
        var actions = new ContextMenu { Style = (Style)FindResource("TaskActions") };
        var edit = new MenuItem { Header = Label("edit", "编辑", ink), Background = C(ActiveFill) };
        var delete = new MenuItem { Header = Label("trash", "删除", red), Background = C("#FCEDE9") };
        AutomationProperties.SetName(edit, "编辑任务");
        AutomationProperties.SetName(delete, "删除任务");
        edit.Click += delegate { if (modal == null && valid()) onEdit(); };
        delete.Click += delegate { if (modal == null && valid()) onDelete(); };
        actions.Items.Add(edit);
        actions.Items.Add(delete);
        return actions;
    }

    IInputElement returnFocus;
    void AskDelete(Entry task)
    {
        if (modal != null || !book.Items.Contains(task))
            return;
        string details = task.Daily ? "删除后不再重复，且无法恢复。" : "删除后无法恢复。";
        if (task.Done.Count > 0)
            details = (task.Daily ? "每日重复将停止，" : "") + task.Done.Count +
                      " 条完成记录也会一并删除。\n此操作无法撤销。";
        ConfirmRemoval(task.Daily ? "删除每日任务？" : "删除任务？", task.Title, details, delegate
        {
            int index = book.Items.IndexOf(task);
            if (index >= 0)
            {
                book.Items.RemoveAt(index);
                if (!Save())
                {
                    book.Items.Insert(index, task);
                    return false;
                }
            }
            return true;
        }, delegate
        {
            if (editing == task)
                ResetEditor();
            Draw(DateTime.Now);
        });
    }
    void ConfirmRemoval(string question, string name, string details, Func<bool> remove, Action refresh)
    {
        if (modal != null)
            return;
        var card = ModalCard(386);
        var content = Stack();
        card.Child = content;
        content.Margin = new Thickness(24, 23, 24, 21);
        var heading = At(content, Stack(true));
        var badge = At(heading, Box("#FBECE8", 12));
        badge.Width = badge.Height = 38;
        badge.Child = I("trash", red, 22);
        At(heading, Txt(question, 19, ink, true), 12);
        var title = At(content, Txt(name, 16, ink, true), 0, 17);
        title.TextWrapping = TextWrapping.Wrap;
        title.LineHeight = 24;
        Info(content, details, 6);
        var buttons = At(content, Stack(true), 0, 23);
        buttons.HorizontalAlignment = HorizontalAlignment.Right;
        var cancel = At(buttons, Btn(Txt("取消", 14, ink), Dismiss, "#F4F2F1", 84, 36));
        AutomationProperties.SetName(cancel, "取消删除");
        var confirm = At(buttons, Btn(Txt("删除", 14, white, true), delegate
        {
            if (remove())
            {
                Dismiss();
                refresh();
            }
        }, red, 84, 36), 10);
        AutomationProperties.SetName(confirm, "确认删除");
        cancel.Focus();
    }
    Border ModalCard(double width)
    {
        returnFocus = Keyboard.FocusedElement;
        modal = At(layout, new Grid { Background = C("#53302726") });
        Grid.SetColumnSpan(modal, 2);
        KeyboardNavigation.SetTabNavigation(modal, KeyboardNavigationMode.Cycle);
        KeyboardNavigation.SetControlTabNavigation(modal, KeyboardNavigationMode.Cycle);
        KeyboardNavigation.SetDirectionalNavigation(modal, KeyboardNavigationMode.Contained);
        modal.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
        {
            if (e.OriginalSource == sender)
            {
                e.Handled = true;
                Dismiss();
            }
        };
        var card = At(modal, Box(white, 20));
        card.Width = width;
        Center(card);
        Shadow(card, 9, 32, .16);
        return card;
    }
    void Dismiss()
    {
        if (modal != null)
        {
            layout.Children.Remove(modal);
            modal = null;
            body.Visibility = Visibility.Visible;
            var focus = returnFocus;
            returnFocus = null;
            if (focus != null)
                Keyboard.Focus(focus);
        }
    }
    void Settings()
    {
        if (modal != null)
            return;
        body.Visibility = Visibility.Collapsed;
        modal = At(layout, new Grid { Background = C(white) });
        Grid.SetColumn(modal, 1);
        var view =
            At(modal, new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto }, 0, 38, 6, 12);
        var p = Stack();
        view.Content = p;
        p.MaxWidth = 570;
        p.Margin = new Thickness(32, 12, 32, 28);
        var top = At(p, new Grid());
        At(top, Txt("微信提醒", 25, ink, true));
        Right(At(top, Btn("返回清单", Dismiss, fog, 90, 35)));
        Info(p, "电脑保持唤醒时，晴单会通过 PushPlus 公众号提醒你。", 14);
        var head = At(p, new Grid(), 0, 28);
        At(head, Txt("PushPlus 令牌", 15, ink, true));
        var instructions = Stack();
        instructions.Visibility = Visibility.Collapsed;
        var help = Btn(Txt("如何获取令牌？", 13, blue), delegate {
            instructions.Visibility = instructions.IsVisible ? Visibility.Collapsed : Visibility.Visible;
        }, "Transparent", 108, 30);
        Right(At(head, help));
        At(p, instructions);
        Info(instructions,
             "用微信扫码登录 PushPlus，关注公众号并按提示实名认证。然后进入「一对一消息」，复制令牌。", 4);
        var link = At(instructions, Btn(Txt("打开 PushPlus 官网", 14, blue, true), delegate {
                          try
                          {
                              System.Diagnostics.Process.Start("https://www.pushplus.plus/");
                          }
                          catch
                          {
                              MessageBox.Show("请在浏览器打开 https://www.pushplus.plus/");
                          }
                      }, fog, 178, 36), 0, 10, 0, 8);
        link.HorizontalAlignment = HorizontalAlignment.Left;
        var wrapper = At(p, Box("#FFFCFA", 7), 0, 8);
        wrapper.BorderBrush = C("#DDD7D2");
        wrapper.BorderThickness = new Thickness(1);
        var token = new PasswordBox { Height = 42,
                                      BorderThickness = new Thickness(0),
                                      Padding = new Thickness(10, 0, 10, 0),
                                      Background = Brushes.Transparent,
                                      VerticalContentAlignment = VerticalAlignment.Center,
                                      MaxLength = 128 };
        wrapper.Child = token;
        AutomationProperties.SetName(token, "PushPlus 令牌");
        try
        {
            token.Password = book.ReadToken();
        }
        catch
        {
            status = "请重新输入令牌。";
        }
        Info(p, "令牌由 Windows 加密保存。清空后保存即可关闭微信提醒。", 7);
        var privacy = Choice(p, "在微信里隐藏任务名称", book.PrivateMode);
        Info(p, "开启后只发送提醒时间和任务数量。备注始终留在电脑上。", 6);
        var feedback = Info(p, status == "" ? "发送测试消息后，请在微信里确认收件。" : status, 28);
        var actions = At(p, new Grid(), 0, 12);
        var test = At(actions, Btn("发送测试消息",
                                   () =>
                                   {},
                                   fog, 130, 38));
        test.HorizontalAlignment = HorizontalAlignment.Left;
        test.Click += async delegate
        {
            var key = token.Password.Trim();
            if (key.Length == 0)
            {
                feedback.Text = "请先粘贴令牌。";
                return;
            }
            test.IsEnabled = false;
            feedback.Text = "正在提交测试消息…";
            feedback.Text =
                await WeChat.Send(key, "这是晴单发来的测试消息。若你能在微信看到这条消息，说明推送已接通。", true);
            test.IsEnabled = true;
        };
        Right(At(actions, Primary("保存设置", delegate {
                     var old = book.ProtectedToken;
                     bool prev = book.PrivateMode;
                     try
                     {
                         book.ProtectedToken = Notebook.Protect(token.Password.Trim());
                     }
                     catch
                     {
                         feedback.Text = "Windows 未能加密令牌，请重试。";
                         return;
                     }
                     book.PrivateMode = privacy.IsChecked == true;
                     if (!Save())
                     {
                         book.ProtectedToken = old;
                         book.PrivateMode = prev;
                         return;
                     }
                     status = "";
                     Dismiss();
                     Draw(DateTime.Now);
                 })));
        token.Focus();
        token.SelectAll();
    }
}
