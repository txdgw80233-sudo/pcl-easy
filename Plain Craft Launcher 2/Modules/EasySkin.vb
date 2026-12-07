Imports System.Runtime.InteropServices
Imports System.Windows.Interop
Imports System.Windows.Media
Imports System.Windows.Threading

''' <summary>
''' 界面风格：0 默认，1 Windows 11 风格，2 iOS 液态玻璃。
''' 在主题配色之上再加一层「表面」风格：窗口背景、毛玻璃特效、卡片与按钮圆角。
''' </summary>
Public Module EasySkin

    Public Const StyleDefault As Integer = 0
    Public Const StyleWindows As Integer = 1
    Public Const StyleGlass As Integer = 2

    '当前风格与卡片/按钮参数（MyCard、MyButton 会读取）
    Public StyleNow As Integer = StyleDefault
    Public CardRadius As Double = 5
    Public CardAlpha As Byte = 245
    Public CardColor As Color = Colors.White
    Public BtnRadius As Double = 3

    ''' <summary>
    ''' 设置主题色（Hue/Sat）。传 -1 表示恢复该界面风格的默认配色。
    ''' </summary>
    Public Sub SetThemeColor(Hue As Integer, Sat As Integer)
        Settings.Set("EasyThemeHue", Hue)
        Settings.Set("EasyThemeSat", Sat)
        Apply(StyleNow)
    End Sub

    ''' <summary>
    ''' 主题色设置被改动（含导入设置）时重新应用。
    ''' </summary>
    Public Sub OnThemeColorChanged(Value As Object)
        Apply(StyleNow)
    End Sub

    ''' <summary>
    ''' 设置项变化时由 Settings 调用。
    ''' </summary>
    Public Sub OnStyleChanged(Value As Object)
        Dim Style As Integer = StyleDefault
        Try
            If Value IsNot Nothing Then Style = CInt(Value)
        Catch
        End Try
        Apply(Style)
    End Sub

    ''' <summary>
    ''' 应用界面风格。不传参数时读取设置里的值。
    ''' </summary>
    Public Sub Apply(Optional Style As Integer = -1)
        If Style < 0 Then
            Try
                Style = Settings.Get(Of Integer)("EasyUiStyle")
            Catch
                Style = StyleDefault
            End Try
        End If
        StyleNow = Style
        '先按风格换一套配色，再由 ApplySurface 覆盖表面
        Select Case Style
            Case StyleWindows
                ColorHue = 210 : ColorSat = 62 : ColorLightAdjust = -5 : ColorHueTopbarDelta = 0
            Case StyleGlass
                ColorHue = 211 : ColorSat = 88 : ColorLightAdjust = 4 : ColorHueTopbarDelta = 0
            Case Else
                ColorHue = 210 : ColorSat = 85 : ColorLightAdjust = 0 : ColorHueTopbarDelta = 0
        End Select
        '主题色覆盖：用户选过色就压过风格默认值
        Try
            Dim HueOver As Integer = Settings.Get(Of Integer)("EasyThemeHue")
            Dim SatOver As Integer = Settings.Get(Of Integer)("EasyThemeSat")
            If HueOver >= 0 Then ColorHue = HueOver
            If SatOver >= 0 Then ColorSat = SatOver
        Catch
        End Try
        ThemeNow = -1 '强制重新计算颜色
        ThemeRefresh(Style)
        RunInUi(AddressOf ApplySurface)
    End Sub

    ''' <summary>
    ''' 覆盖窗口与控件的表面样式（在 ThemeRefresh 之后执行）。
    ''' </summary>
    Private Sub ApplySurface()
        Try
            If FrmMain Is Nothing OrElse Not FrmMain.IsLoaded Then Return
            Dim R = Application.Current.Resources
            Select Case StyleNow
                Case StyleWindows
                    CardRadius = 8 : CardAlpha = 255 : CardColor = Color.FromRgb(255, 255, 255) : BtnRadius = 4
                    R("EasyBtnRadius") = New CornerRadius(BtnRadius)
                    FrmMain.PanTitle.Background = New SolidColorBrush(CType(Color2, Color))
                    FrmMain.PanForm.Background = New SolidColorBrush(Color.FromArgb(210, 243, 243, 243))
                    R("ColorBrush1") = New SolidColorBrush(Color.FromRgb(229, 229, 229))
                    SetBackdrop(FrmMain, 2) 'Mica
                Case StyleGlass
                    CardRadius = 24 : CardAlpha = 150 : CardColor = Color.FromRgb(255, 255, 255) : BtnRadius = 999
                    R("EasyBtnRadius") = New CornerRadius(BtnRadius)
                    FrmMain.PanTitle.Background = New LinearGradientBrush(CType(Color2, Color), CType(Color4, Color), New Point(0, 0), New Point(1, 0))
                    FrmMain.PanForm.Background = New SolidColorBrush(Color.FromArgb(88, 255, 255, 255))
                    R("ColorBrush1") = New SolidColorBrush(Color.FromArgb(46, 60, 60, 67))
                    SetBackdrop(FrmMain, 4) 'Acrylic
                Case Else
                    CardRadius = 5 : CardAlpha = 245 : CardColor = Color.FromRgb(255, 255, 255) : BtnRadius = 3
                    R("EasyBtnRadius") = New CornerRadius(BtnRadius)
                    SetBackdrop(FrmMain, 0)
            End Select
            RefreshCards(FrmMain)
        Catch ex As Exception
            Logger.Warn(ex, "应用界面风格失败")
        End Try
    End Sub

    ''' <summary>
    ''' 让已经创建出来的卡片立即换肤（新打开的页面本来就会用新参数）。
    ''' </summary>
    Private Sub RefreshCards(Root As DependencyObject)
        If Root Is Nothing Then Return
        Dim Count = VisualTreeHelper.GetChildrenCount(Root)
        For i = 0 To Count - 1
            Dim Child = VisualTreeHelper.GetChild(Root, i)
            Dim Card = TryCast(Child, MyCard)
            If Card IsNot Nothing Then Card.ApplySkin()
            RefreshCards(Child)
        Next
    End Sub

    '#Region "窗口毛玻璃"

    Private Const DWMWA_SYSTEMBACKDROP_TYPE As Integer = 38
    Private Const WCA_ACCENT_POLICY As Integer = 19
    Private Const ACCENT_DISABLED As Integer = 0
    Private Const ACCENT_ENABLE_ACRYLICBLURBEHIND As Integer = 4

    Private Structure AccentPolicy
        Public AccentState As Integer
        Public AccentFlags As Integer
        Public GradientColor As Integer
        Public AnimationId As Integer
    End Structure

    Private Structure WindowCompositionAttributeData
        Public Attribute As Integer
        Public Data As IntPtr
        Public SizeOfData As Integer
    End Structure

    <DllImport("dwmapi.dll")>
    Private Function DwmSetWindowAttribute(hwnd As IntPtr, attr As Integer, ByRef value As Integer, size As Integer) As Integer
    End Function

    <DllImport("user32.dll")>
    Private Function SetWindowCompositionAttribute(hwnd As IntPtr, ByRef data As WindowCompositionAttributeData) As Integer
    End Function

    ''' <summary>
    ''' 0 关闭；2 Mica（Windows 11）；4 亚克力模糊。
    ''' </summary>
    Private Sub SetBackdrop(Window As Window, Kind As Integer)
        Try
            Dim Hwnd = New WindowInteropHelper(Window).Handle
            If Hwnd = IntPtr.Zero Then Return
            If Kind = 2 Then
                Dim Value As Integer = 2
                DwmSetWindowAttribute(Hwnd, DWMWA_SYSTEMBACKDROP_TYPE, Value, 4)
                SetAccent(Hwnd, ACCENT_DISABLED, 0)
            ElseIf Kind = 4 Then
                Dim Value As Integer = 0
                DwmSetWindowAttribute(Hwnd, DWMWA_SYSTEMBACKDROP_TYPE, Value, 4)
                SetAccent(Hwnd, ACCENT_ENABLE_ACRYLICBLURBEHIND, &H99FFFFFF)
            Else
                Dim Value As Integer = 0
                DwmSetWindowAttribute(Hwnd, DWMWA_SYSTEMBACKDROP_TYPE, Value, 4)
                SetAccent(Hwnd, ACCENT_DISABLED, 0)
            End If
        Catch ex As Exception
            Logger.Warn(ex, "设置窗口背景特效失败（系统可能不支持）")
        End Try
    End Sub

    Private Sub SetAccent(Hwnd As IntPtr, State As Integer, Tint As Integer)
        Dim Policy As New AccentPolicy With {.AccentState = State, .AccentFlags = 2, .GradientColor = Tint}
        Dim Size = Marshal.SizeOf(GetType(AccentPolicy))
        Dim Ptr = Marshal.AllocHGlobal(Size)
        Try
            Marshal.StructureToPtr(Policy, Ptr, False)
            Dim Data As New WindowCompositionAttributeData With {.Attribute = WCA_ACCENT_POLICY, .Data = Ptr, .SizeOfData = Size}
            SetWindowCompositionAttribute(Hwnd, Data)
        Finally
            Marshal.FreeHGlobal(Ptr)
        End Try
    End Sub

    '#End Region

End Module
