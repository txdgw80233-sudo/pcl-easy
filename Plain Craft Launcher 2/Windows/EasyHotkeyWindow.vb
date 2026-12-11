Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Input
Imports System.Windows.Media

Namespace Windows

    ''' <summary>指令工坊的全局热键设置：按下组合键即可保存。</summary>
    Public Class EasyHotkeyWindow
        Inherits Window

        Private ReadOnly TxtKey As New TextBox
        Private ReadOnly LabTip As New TextBlock
        Private Pending As String = ""

        Public Sub New()
            Title = "指令工坊 - 快捷键设置"
            Width = 440
            Height = 250
            ResizeMode = ResizeMode.NoResize
            WindowStartupLocation = WindowStartupLocation.CenterOwner
            ShowInTaskbar = False
            Background = New SolidColorBrush(Color.FromRgb(&HF7, &HF9, &HFC))

            Dim Root As New StackPanel With {.Margin = New Thickness(20)}
            Dim LabTitle As New TextBlock With {.Text = "设置呼出快捷键", .FontSize = 18, .FontWeight = FontWeights.Bold}
            Root.Children.Add(LabTitle)

            Dim LabDesc As New TextBlock With {
                .Text = "点一下下面的框，然后直接按下你想要的组合键（例如 Ctrl+Alt+K、Alt+M、F8）。建议带 Ctrl 或 Alt，避免和游戏按键冲突。",
                .TextWrapping = TextWrapping.Wrap,
                .Foreground = New SolidColorBrush(Color.FromRgb(&H66, &H66, &H66)),
                .Margin = New Thickness(0, 8, 0, 10)}
            Root.Children.Add(LabDesc)

            TxtKey.IsReadOnly = True
            TxtKey.FontSize = 16
            TxtKey.TextAlignment = TextAlignment.Center
            TxtKey.Height = 42
            TxtKey.Margin = New Thickness(0, 0, 0, 8)
            TxtKey.Text = EasyCmds.HotkeySetting()
            TxtKey.Cursor = Cursors.Hand
            AddHandler TxtKey.PreviewKeyDown, AddressOf OnKeyDown
            Root.Children.Add(TxtKey)

            LabTip.Text = "当前生效：" & If(EasyCmds.StudioHotkeyDisplay <> "", EasyCmds.StudioHotkeyDisplay, EasyCmds.HotkeySetting())
            LabTip.Foreground = New SolidColorBrush(Color.FromRgb(&H88, &H88, &H88))
            Root.Children.Add(LabTip)

            Dim Buttons As New StackPanel With {.Orientation = Orientation.Horizontal, .HorizontalAlignment = HorizontalAlignment.Right, .Margin = New Thickness(0, 16, 0, 0)}
            Dim BtnReset As New Button With {.Content = "恢复默认", .Width = 90, .Height = 30, .Margin = New Thickness(0, 0, 8, 0)}
            AddHandler BtnReset.Click, Sub(s, e)
                                           TxtKey.Text = "Ctrl+Alt+K"
                                           Pending = "Ctrl+Alt+K"
                                           LabTip.Text = "将设置为：Ctrl+Alt+K"
                                       End Sub
            Dim BtnCancel As New Button With {.Content = "取消", .Width = 80, .Height = 30, .Margin = New Thickness(0, 0, 8, 0), .IsCancel = True}
            AddHandler BtnCancel.Click, Sub(s, e) Close()
            Dim BtnSave As New Button With {.Content = "保存", .Width = 90, .Height = 30, .IsDefault = True}
            AddHandler BtnSave.Click, AddressOf SaveClick
            Buttons.Children.Add(BtnReset)
            Buttons.Children.Add(BtnCancel)
            Buttons.Children.Add(BtnSave)
            Root.Children.Add(Buttons)

            Content = Root
            AddHandler Loaded, AddressOf OnLoaded
        End Sub

        Private Sub OnKeyDown(sender As Object, e As KeyEventArgs)
            If e.Key = Key.Tab OrElse e.Key = Key.Enter OrElse e.Key = Key.Escape Then Return
            Dim KeyCode = If(e.Key = Key.System, e.SystemKey, e.Key)
            If KeyCode = Key.LeftCtrl OrElse KeyCode = Key.RightCtrl OrElse KeyCode = Key.LeftAlt OrElse KeyCode = Key.RightAlt OrElse
               KeyCode = Key.LeftShift OrElse KeyCode = Key.RightShift OrElse KeyCode = Key.LWin OrElse KeyCode = Key.RWin Then
                e.Handled = True
                Return
            End If
            Dim Parts As New List(Of String)
            If Keyboard.Modifiers.HasFlag(ModifierKeys.Control) Then Parts.Add("Ctrl")
            If Keyboard.Modifiers.HasFlag(ModifierKeys.Alt) Then Parts.Add("Alt")
            If Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) Then Parts.Add("Shift")

            Dim KeyName As String = ""
            If KeyCode >= Key.A AndAlso KeyCode <= Key.Z Then
                KeyName = KeyCode.ToString()
            ElseIf KeyCode >= Key.F1 AndAlso KeyCode <= Key.F12 Then
                KeyName = KeyCode.ToString()
            ElseIf KeyCode >= Key.D0 AndAlso KeyCode <= Key.D9 Then
                KeyName = ChrW(AscW("0"c) + (KeyCode - Key.D0))
            ElseIf KeyCode >= Key.NumPad0 AndAlso KeyCode <= Key.NumPad9 Then
                KeyName = ChrW(AscW("0"c) + (KeyCode - Key.NumPad0))
            ElseIf KeyCode = Key.Space Then
                KeyName = "Space"
            Else
                e.Handled = True
                LabTip.Text = "这个键不支持，请用字母、数字、F1~F12 或空格"
                Return
            End If

            If Parts.Count = 0 AndAlso Not KeyName.StartsWith("F") Then
                e.Handled = True
                LabTip.Text = "请至少加上 Ctrl / Alt / Shift 中的一个"
                Return
            End If

            Parts.Add(KeyName)
            Pending = String.Join("+", Parts)
            TxtKey.Text = Pending
            LabTip.Text = "将设置为：" & Pending
            e.Handled = True
        End Sub

        Private Sub SaveClick(sender As Object, e As RoutedEventArgs)
            Dim T = If(String.IsNullOrWhiteSpace(Pending), TxtKey.Text.Trim(), Pending)
            If Not EasyCmds.ApplyHotkey(T) Then Return
            Settings.Set("EasyStudioHotkey", T)
            LabTip.Text = "已保存：" & EasyCmds.StudioHotkeyDisplay
            Hint("快捷键已改为 " & EasyCmds.StudioHotkeyDisplay, Log:=False)
            Close()
        End Sub
    
        Private Sub OnLoaded(sender As Object, e As RoutedEventArgs)
            TxtKey.Focus()
            Try
                Dim Area = SystemParameters.WorkArea
                If Width > Area.Width Then Width = Area.Width - 20
                If Left + Width > Area.Right Then Left = Area.Right - Width - 8
                If Top + Height > Area.Bottom Then Top = Area.Bottom - Height - 8
                If Left < Area.Left Then Left = Area.Left + 8
                If Top < Area.Top Then Top = Area.Top + 8
            Catch
            End Try
        End Sub
End Class

End Namespace
