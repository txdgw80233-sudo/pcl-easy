Public Class MyMsgText

    Private ReadOnly MyConverter As MyMsgBoxConverter
    Private ReadOnly Uuid As Integer = GetUuid()
    Private FullText As String = ""
    Private ShortText As String = ""
    Private ShowingDetail As Boolean = False

    Public Sub New(Converter As MyMsgBoxConverter)
        Try

            InitializeComponent()
            Btn1.Name = Btn1.Name & GetUuid()
            Btn2.Name = Btn2.Name & GetUuid()
            Btn3.Name = Btn3.Name & GetUuid()
            MyConverter = Converter
            LabTitle.Text = Converter.Title
            LabCaption.Text = Converter.Text
            PrepareText(Converter.Text)
            Btn1.Text = Converter.Button1
            If Converter.IsWarn Then
                Btn1.ColorType = MyButton.ColorState.Red
                LabTitle.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrushRedLight")
            End If
            Btn2.Text = Converter.Button2
            Btn3.Text = Converter.Button3
            Btn2.Visibility = If(Converter.Button2 = "", Visibility.Collapsed, Visibility.Visible)
            Btn3.Visibility = If(Converter.Button3 = "", Visibility.Collapsed, Visibility.Visible)
            ShapeLine.StrokeThickness = GetWPFSize(1)
            AddHandler BtnCopy.Click, AddressOf BtnCopy_Click
            AddHandler BtnHelp.Click, AddressOf BtnHelp_Click
            AddHandler BtnDetails.Click, AddressOf BtnDetails_Click
            BtnHelp.Visibility = If(Converter.IsWarn OrElse FullText.Contains("详细错误信息"), Visibility.Visible, Visibility.Collapsed)

        Catch ex As Exception
            Logger.Error(ex, "普通弹窗初始化失败", LogBehavior.Toast)
        End Try
    End Sub

    Private Sub Load(sender As Object, e As EventArgs) Handles MyBase.Loaded
        Try

            'UI 初始化
            If Btn2.IsVisible AndAlso Not Btn1.ColorType = MyButton.ColorState.Red Then Btn1.ColorType = MyButton.ColorState.Highlight
            Btn1.Focus()
            '动画
            Opacity = 0
            AniStart(AaColor(FrmMain.PanMsg, Grid.BackgroundProperty, If(MyConverter.IsWarn, New MyColor(140, 80, 0, 0), New MyColor(90, 0, 0, 0)) - FrmMain.PanMsg.Background, 200), "PanMsg Background")
            AniStart({
                AaOpacity(Me, 1, 120, 60),
                AaDouble(Sub(i) TransformPos.Y += i, -TransformPos.Y, 300, 60, New AniEaseOutBack(AniEasePower.Weak)),
                AaDouble(Sub(i) TransformRotate.Angle += i, -TransformRotate.Angle, 300, 60, New AniEaseOutFluent(AniEasePower.Weak))
            }, "MyMsgBox " & Uuid)
            '记录日志
            Logger.Info($"普通弹窗：{LabTitle.Text}{vbCrLf}{LabCaption.Text}")

        Catch ex As Exception
            Logger.Error(ex, "普通弹窗加载失败", LogBehavior.Toast)
        End Try
    End Sub
    Private Sub Close()
        '结束线程阻塞
        If MyConverter.ForceWait OrElse Not MyConverter.Button2 = "" Then MyConverter.WaitFrame.Continue = False
        Interop.ComponentDispatcher.PopModal()
        '动画
        AniStart({
            AaCode(
            Sub()
                If Not WaitingMyMsgBox.Any() Then
                    AniStart(AaColor(FrmMain.PanMsg, Grid.BackgroundProperty, New MyColor(0, 0, 0, 0) - FrmMain.PanMsg.Background, 200, Ease:=New AniEaseOutFluent(AniEasePower.Weak)))
                End If
            End Sub, 30),
            AaOpacity(Me, -Opacity, 80, 20),
            AaDouble(Sub(i) TransformPos.Y += i, 20 - TransformPos.Y, 150, 0, New AniEaseOutFluent),
            AaDouble(Sub(i) TransformRotate.Angle += i, 6 - TransformRotate.Angle, 150, 0, New AniEaseInFluent(AniEasePower.Weak)),
            AaCode(Sub() CType(Parent, Grid).Children.Remove(Me), , True)
        }, "MyMsgBox " & Uuid)
    End Sub

    Public Sub Btn1_Click() Handles Btn1.Click
        If MyConverter.IsExited Then Return
        If MyConverter.Button1Action IsNot Nothing Then
            MyConverter.Button1Action()
        Else
            MyConverter.IsExited = True
            MyConverter.Result = 1
            Close()
        End If
    End Sub
    Public Sub Btn2_Click() Handles Btn2.Click
        If MyConverter.IsExited Then Return
        If MyConverter.Button2Action IsNot Nothing Then
            MyConverter.Button2Action()
        Else
            MyConverter.IsExited = True
            MyConverter.Result = 2
            Close()
        End If
    End Sub
    Public Sub Btn3_Click() Handles Btn3.Click
        If MyConverter.IsExited Then Return
        If MyConverter.Button3Action IsNot Nothing Then
            MyConverter.Button3Action()
        Else
            MyConverter.IsExited = True
            MyConverter.Result = 3
            Close()
        End If
    End Sub

    '一键求助：复制完整错误 + 打包诊断信息 + 提醒发出去
    Private Sub BtnHelp_Click(sender As Object, e As MouseButtonEventArgs)
        Dim TempFile As String = IO.Path.Combine(IO.Path.GetTempPath(), "PCL报错信息_" & Now.ToString("yyyyMMdd_HHmmss") & ".txt")
        Try
            IO.File.WriteAllText(TempFile, LabTitle.Text & vbCrLf & vbCrLf & FullText, System.Text.Encoding.UTF8)
        Catch ex As Exception
            Logger.Warn(ex, "写入报错信息文件失败")
        End Try
        Dim Copied As Boolean = False
        Try
            Clipboard.SetText(LabTitle.Text & vbCrLf & vbCrLf & FullText)
            Copied = True
            BtnCopy.Text = "已复制"
        Catch ex As Exception
            Logger.Warn(ex, "复制弹窗文字失败")
        End Try
        Dim Package As String = ""
        Dim PackageError As String = ""
        Try
            Dim Extra As New Dictionary(Of String, String)
            If IO.File.Exists(TempFile) Then Extra("报错信息.txt") = TempFile
            Package = EasyDiag.Export(Extra, "PCL求助包_")
        Catch ex As Exception
            PackageError = ex.Message
            Logger.Warn(ex, "导出求助包失败")
        End Try
        Dim Msg As String = "接下来把下面两样发给帮你的人就行：" & vbCrLf & vbCrLf
        Msg &= If(Copied, "1. 错误代码：已经复制到剪贴板，直接在聊天窗口粘贴。" & vbCrLf,
                             "1. 错误代码：没能自动复制，可以点「复制文字」手动复制。" & vbCrLf)
        If Package <> "" Then
            Dim OnDesktop As Boolean = Package.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), StringComparison.OrdinalIgnoreCase)
            Msg &= "2. 诊断包：" & Package & vbCrLf & If(OnDesktop, "   （已经在桌面上，里面是日志和这份报错）", "   （里面是日志和这份报错）")
        Else
            Msg &= "2. 诊断包：这次没能生成（" & PackageError & "）。" & vbCrLf & "   可以把这份报错文字直接发出去，或到「设置 → 其他 → 百宝箱 → 导出诊断包」手动导一次。"
        End If
        Msg &= vbCrLf & vbCrLf & "对方一般看这两样就能判断问题。"
        '关掉当前报错弹窗，让提醒直接显示出来
        MyConverter.IsExited = True
        MyConverter.Result = 1
        Close()
        MyMsgBox(Msg, "求助信息已准备好", "知道了")
    End Sub

    '把报错拆成「人话摘要 + 详细内容」，默认只显示摘要
    Private Sub PrepareText(Text As String)
        FullText = If(Text, "")
        Dim Lines As String() = FullText.Replace(vbCrLf, vbLf).Split(ChrW(10))
        Dim Cut As Integer = -1
        For i = 0 To Lines.Length - 1
            If Lines(i).Contains("详细错误信息") Then
                Cut = i
                Exit For
            End If
        Next
        If Cut > 0 Then
            ShortText = String.Join(vbCrLf, Lines.Take(Cut)).Trim()
        Else
            ShortText = FullText.Trim()
        End If
        If Cut > 0 AndAlso ShortText.Length > 0 Then
            LabCaption.Text = ShortText & vbCrLf & vbCrLf &
                "错误类型：" & GuessErrorKind(FullText) & "。" & vbCrLf &
                "需要求助时，点「显示详细信息」再点「复制文字」，把内容发给别人就行。"
            BtnDetails.Visibility = Visibility.Visible
        Else
            BtnDetails.Visibility = Visibility.Collapsed
        End If
    End Sub

    Private Function GuessErrorKind(Text As String) As String
        Dim T As String = If(Text, "")
        If T.Contains("访问被拒绝") OrElse T.Contains("权限不足") OrElse T.Contains("UnauthorizedAccess") Then Return "没有权限（E-PERM）"
        If T.Contains("HttpRequestException") OrElse T.Contains("连接") OrElse T.Contains("超时") OrElse T.Contains("timed out") OrElse T.Contains("Network") Then Return "网络连接失败（E-NET）"
        If T.Contains("被另一个进程") OrElse T.Contains("占用") OrElse T.Contains("正在使用") Then Return "文件被其它程序占用（E-FILE）"
        If T.Contains("找不到文件") OrElse T.Contains("FileNotFound") OrElse T.Contains("不存在") Then Return "文件不存在或已丢失（E-MISS）"
        If T.Contains("OutOfMemory") OrElse T.Contains("内存不足") Then Return "内存不足（E-MEM）"
        If T.Contains("未将对象引用") OrElse T.Contains("NullReference") Then Return "程序内部错误（E-NULL）"
        If T.Contains("下载失败") OrElse T.Contains("获取版本列表") Then Return "下载失败（E-DL）"
        Return "未知错误（E-OTHER）"
    End Function

    Private Sub BtnDetails_Click(sender As Object, e As MouseButtonEventArgs)
        Try
            ShowingDetail = Not ShowingDetail
            If ShowingDetail Then
                LabCaption.Text = FullText
                BtnDetails.Text = "只看摘要"
            Else
                LabCaption.Text = ShortText & vbCrLf & vbCrLf &
                    "错误类型：" & GuessErrorKind(FullText) & "。" & vbCrLf &
                    "需要求助时，点「显示详细信息」再点「复制文字」，把内容发给别人就行。"
                BtnDetails.Text = "显示详细信息"
            End If
        Catch ex As Exception
            Logger.Error(ex, "切换报错详情失败")
        End Try
    End Sub

    Private Sub BtnCopy_Click(sender As Object, e As MouseButtonEventArgs)
        Try
            Clipboard.SetText(If(FullText, LabCaption.Text))
            BtnCopy.Text = "已复制"
        Catch ex As Exception
            Logger.Error(ex, "复制弹窗文字失败", LogBehavior.Toast, "复制失败，可以手动选中文字后按 Ctrl+C。")
        End Try
    End Sub

    Private Sub Drag(sender As Object, e As MouseButtonEventArgs) Handles PanBorder.MouseLeftButtonDown, LabTitle.MouseLeftButtonDown
        On Error Resume Next
        If e.GetPosition(ShapeLine).Y <= 2 Then FrmMain.DragMove()
    End Sub

End Class
