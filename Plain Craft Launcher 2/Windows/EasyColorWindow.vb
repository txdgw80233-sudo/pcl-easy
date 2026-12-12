Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Media

Namespace Windows
    ''' <summary>自定义主题色：RGB 三个滑条 + 实时预览。</summary>
    Public Class EasyColorWindow
        Inherits Window

        Public Property ResultColor As Color = Colors.RoyalBlue
        Public Property Confirmed As Boolean = False

        Private ReadOnly Sr As New Slider
        Private ReadOnly Sg As New Slider
        Private ReadOnly Sb As New Slider
        Private ReadOnly Lr As New TextBlock
        Private ReadOnly Lg As New TextBlock
        Private ReadOnly Lb As New TextBlock
        Private ReadOnly Preview As New Border
        Private ReadOnly HexText As New TextBlock

        Public Sub New(Initial As Color)
            Me.Title = "自定义主题色"
            Me.Width = 400
            Me.Height = 340
            Me.WindowStartupLocation = WindowStartupLocation.CenterOwner
            Me.ResizeMode = ResizeMode.NoResize
            Me.ShowInTaskbar = False
            ResultColor = Initial

            Dim root As New Grid With {.Margin = New Thickness(22, 18, 22, 16)}
            For i = 0 To 5
                root.RowDefinitions.Add(New RowDefinition With {.Height = GridLength.Auto})
            Next
            root.RowDefinitions.Add(New RowDefinition With {.Height = New GridLength(1, GridUnitType.Star)})

            Dim tip As New TextBlock With {.Text = "拖动 R / G / B 滑条，右边是实际效果。确定后整套界面都会换成这个颜色。", .TextWrapping = TextWrapping.Wrap, .Margin = New Thickness(0, 0, 0, 12)}
            tip.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrushGray2")
            Grid.SetRow(tip, 0)
            root.Children.Add(tip)

            Dim panel As New StackPanel
            Grid.SetRow(panel, 1)
            root.Children.Add(panel)
            panel.Children.Add(MakeRow("红 R", Sr, Lr))
            panel.Children.Add(MakeRow("绿 G", Sg, Lg))
            panel.Children.Add(MakeRow("蓝 B", Sb, Lb))

            Preview.Height = 56
            Preview.CornerRadius = New CornerRadius(8)
            Preview.Margin = New Thickness(0, 10, 0, 6)
            Preview.BorderThickness = New Thickness(1)
            Preview.SetResourceReference(Border.BorderBrushProperty, "ColorBrushGray5")
            Grid.SetRow(Preview, 2)
            root.Children.Add(Preview)

            HexText.FontFamily = New FontFamily("Consolas")
            HexText.FontSize = 13
            HexText.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrushGray2")
            HexText.HorizontalAlignment = HorizontalAlignment.Center
            HexText.Margin = New Thickness(0, 0, 0, 8)
            Grid.SetRow(HexText, 3)
            root.Children.Add(HexText)

            Dim btns As New StackPanel With {.Orientation = Orientation.Horizontal, .HorizontalAlignment = HorizontalAlignment.Right, .Margin = New Thickness(0, 6, 0, 0)}
            Grid.SetRow(btns, 4)
            root.Children.Add(btns)
            Dim ok As New Button With {.Content = "确定", .Width = 80, .Height = 32, .Margin = New Thickness(0, 0, 8, 0), .IsDefault = True}
            Dim cancel As New Button With {.Content = "取消", .Width = 80, .Height = 32, .IsCancel = True}
            btns.Children.Add(ok)
            btns.Children.Add(cancel)

            Me.SetResourceReference(Window.BackgroundProperty, "ColorBrushDialog")
            Me.Content = root

            Sr.Value = Initial.R
            Sg.Value = Initial.G
            Sb.Value = Initial.B
            AddHandler Sr.ValueChanged, Sub() RefreshPreview()
            AddHandler Sg.ValueChanged, Sub() RefreshPreview()
            AddHandler Sb.ValueChanged, Sub() RefreshPreview()
            AddHandler ok.Click,
                Sub()
                    ResultColor = Color.FromRgb(CByte(Sr.Value), CByte(Sg.Value), CByte(Sb.Value))
                    Confirmed = True
                    Me.Close()
                End Sub
            RefreshPreview()
        End Sub

        Private Function MakeRow(label As String, s As Slider, t As TextBlock) As Grid
            Dim line As New Grid With {.Margin = New Thickness(0, 5, 0, 5)}
            line.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(44)})
            line.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(1, GridUnitType.Star)})
            line.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(52)})
            Dim lb As New TextBlock With {.Text = label, .VerticalAlignment = VerticalAlignment.Center, .FontWeight = FontWeights.SemiBold}
            lb.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrush1")
            Grid.SetColumn(lb, 0)
            line.Children.Add(lb)
            s.Minimum = 0
            s.Maximum = 255
            s.VerticalAlignment = VerticalAlignment.Center
            Grid.SetColumn(s, 1)
            line.Children.Add(s)
            t.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrush1")
            t.TextAlignment = TextAlignment.Right
            t.VerticalAlignment = VerticalAlignment.Center
            Grid.SetColumn(t, 2)
            line.Children.Add(t)
            Return line
        End Function

        Private Sub RefreshPreview()
            If Preview Is Nothing Then Return
            Dim c As Color = Color.FromRgb(CByte(Sr.Value), CByte(Sg.Value), CByte(Sb.Value))
            Preview.Background = New SolidColorBrush(c)
            Lr.Text = CInt(Sr.Value).ToString()
            Lg.Text = CInt(Sg.Value).ToString()
            Lb.Text = CInt(Sb.Value).ToString()
            HexText.Text = String.Format("#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B)
        End Sub

        ''' <summary>RGB → HSL（H 0-359，S/L 0-100）。</summary>
        Public Shared Function RgbToHsl(c As Color) As HslResult
            Dim r As Double = c.R / 255.0
            Dim g As Double = c.G / 255.0
            Dim b As Double = c.B / 255.0
            Dim max As Double = Math.Max(r, Math.Max(g, b))
            Dim min As Double = Math.Min(r, Math.Min(g, b))
            Dim l As Double = (max + min) / 2.0
            Dim h As Double = 0
            Dim s As Double = 0
            If Math.Abs(max - min) > 0.00001 Then
                Dim d As Double = max - min
                s = If(l > 0.5, d / (2.0 - max - min), d / (max + min))
                If max = r Then
                    h = (g - b) / d + If(g < b, 6.0, 0.0)
                ElseIf max = g Then
                    h = (b - r) / d + 2.0
                Else
                    h = (r - g) / d + 4.0
                End If
                h /= 6.0
            End If
            Return New HslResult With {
                .H = CInt(Math.Round(h * 359)) Mod 360,
                .S = CInt(Math.Round(s * 100)),
                .L = CInt(Math.Round(l * 100))}
        End Function

        Public Structure HslResult
            Public H As Integer
            Public S As Integer
            Public L As Integer
        End Structure
    End Class
End Namespace
