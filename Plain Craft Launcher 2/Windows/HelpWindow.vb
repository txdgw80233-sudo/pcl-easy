Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Media

Namespace Windows

    ''' <summary>
    ''' 通用说明窗口：标题 + 可选中的长文本 + 关闭按钮。
    ''' 不依赖 MyMsgBox 队列，可以在其他弹窗打开时直接覆盖显示。
    ''' </summary>
    Public Class HelpWindow
        Inherits Window

        Public Sub New(Title As String, Body As String)
            Me.Title = Title
            Me.Width = 560
            Me.Height = 470
            Me.Background = New SolidColorBrush(Color.FromRgb(251, 251, 251))
            Me.FontFamily = New FontFamily("Microsoft YaHei UI")
            Me.WindowStartupLocation = WindowStartupLocation.CenterOwner
            Me.ResizeMode = ResizeMode.CanResizeWithGrip
            Me.ShowInTaskbar = False

            Dim Root As New Grid With {.Margin = New Thickness(18)}
            Root.RowDefinitions.Add(New RowDefinition With {.Height = GridLength.Auto})
            Root.RowDefinitions.Add(New RowDefinition With {.Height = GridLength.Auto})
            Root.RowDefinitions.Add(New RowDefinition With {.Height = New GridLength(1, GridUnitType.Star)})
            Root.RowDefinitions.Add(New RowDefinition With {.Height = GridLength.Auto})

            Dim LabTitle As New TextBlock With {
                .Text = Title,
                .FontSize = 22,
                .Foreground = New SolidColorBrush(Color.FromRgb(43, 43, 43)),
                .Margin = New Thickness(0, 0, 0, 8)
            }
            Grid.SetRow(LabTitle, 0)
            Root.Children.Add(LabTitle)

            Dim Line As New Border With {
                .Height = 2,
                .Background = New SolidColorBrush(Color.FromRgb(60, 141, 240)),
                .Margin = New Thickness(0, 0, 0, 12)
            }
            Grid.SetRow(Line, 1)
            Root.Children.Add(Line)

            Dim Box As New TextBox With {
                .Text = Body,
                .IsReadOnly = True,
                .BorderThickness = New Thickness(0),
                .Background = Brushes.Transparent,
                .TextWrapping = TextWrapping.Wrap,
                .AcceptsReturn = True,
                .FontSize = 13.5,
                .Foreground = New SolidColorBrush(Color.FromRgb(92, 92, 92)),
                .VerticalScrollBarVisibility = ScrollBarVisibility.Auto
            }
            Grid.SetRow(Box, 2)
            Root.Children.Add(Box)

            Dim BtnClose As New Button With {
                .Content = "知道了",
                .Width = 104,
                .Height = 34,
                .Padding = New Thickness(0),
                .FontSize = 13,
                .Background = New SolidColorBrush(Color.FromRgb(240, 246, 255)),
                .BorderBrush = New SolidColorBrush(Color.FromRgb(60, 141, 240)),
                .Foreground = New SolidColorBrush(Color.FromRgb(43, 43, 43)),
                .HorizontalAlignment = HorizontalAlignment.Right,
                .Margin = New Thickness(0, 12, 0, 0)
            }
            AddHandler BtnClose.Click, Sub() Me.Close()
            Grid.SetRow(BtnClose, 3)
            Root.Children.Add(BtnClose)

            Me.Content = Root
        End Sub

    End Class

End Namespace
