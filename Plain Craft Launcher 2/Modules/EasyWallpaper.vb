Imports System.IO
Imports System.Runtime.InteropServices
Imports System.Windows.Media.Imaging
Imports WpfRect = System.Windows.Shapes.Rectangle
Imports Newtonsoft.Json.Linq

''' <summary>
''' 壁纸：跟随系统桌面（D）或播放 Wallpaper Engine 的视频壁纸（A）。
''' </summary>
Public Module EasyWallpaper

    Public Const ModeOff As Integer = 0
    Public Const ModeDesktop As Integer = 1
    Public Const ModeWe As Integer = 2
    Public Const ModeFile As Integer = 3
    Public Const ModeImage As Integer = 4

    Public WeVideo As String = ""
    Public LastHint As String = ""

    <DllImport("user32.dll", CharSet:=CharSet.Unicode)>
    Private Function SystemParametersInfoW(uAction As Integer, uParam As Integer, lpvParam As System.Text.StringBuilder, fuWinIni As Integer) As Boolean
    End Function

    ''' <summary>读取当前系统桌面壁纸的图片路径，取不到返回空。</summary>
    Public Function GetDesktopWallpaper() As String
        Try
            Dim sb As New System.Text.StringBuilder(1024)
            If SystemParametersInfoW(&H73, sb.Capacity, sb, 0) AndAlso sb.Length > 0 Then
                Dim p As String = sb.ToString()
                If File.Exists(p) Then Return p
            End If
        Catch ex As Exception
            Logger.Warn("读取桌面壁纸失败：" & ex.Message)
        End Try
        Try
            Dim reg As Object = Microsoft.Win32.Registry.GetValue("HKEY_CURRENT_USER\Control Panel\Desktop", "WallPaper", Nothing)
            If reg IsNot Nothing AndAlso File.Exists(reg.ToString()) Then Return reg.ToString()
        Catch
        End Try
        Return ""
    End Function

    ''' <summary>找 Steam 创意工坊 431960（Wallpaper Engine）里最新的一个视频壁纸，取不到返回空。</summary>
    Public Function FindWeVideo(ByRef hint As String) As String
        LastHint = ""
        Dim roots As New List(Of String)
        Dim env As String = Environment.GetEnvironmentVariable("PCL_WE_ROOT")
        If Not String.IsNullOrWhiteSpace(env) Then roots.Add(env)
        Try
            Dim steam As Object = Microsoft.Win32.Registry.GetValue("HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", Nothing)
            If steam IsNot Nothing Then roots.Add(Path.Combine(steam.ToString(), "steamapps\workshop\content\431960"))
        Catch
        End Try
        For Each drive In {"C", "D", "E", "F"}
            roots.Add(drive & ":\SteamLibrary\steamapps\workshop\content\431960")
            roots.Add(drive & ":\Steam\steamapps\workshop\content\431960")
            roots.Add(drive & ":\Program Files (x86)\Steam\steamapps\workshop\content\431960")
        Next
        Dim best As String = ""
        Dim bestTime As DateTime = DateTime.MinValue
        For Each wpRoot As String In roots
            If Not System.IO.Directory.Exists(wpRoot) Then Continue For
            For Each wpDir As String In System.IO.Directory.GetDirectories(wpRoot)
                Try
                    Dim pj As String = Path.Combine(wpDir, "project.json")
                    If File.Exists(pj) Then
                        Dim jo As JObject = JObject.Parse(File.ReadAllText(pj))
                        Dim rel As String = ""
                        If jo("type")?.ToString() = "video" Then rel = If(jo("file")?.ToString(), "")
                        If Not String.IsNullOrWhiteSpace(rel) Then
                            Dim full As String = Path.Combine(wpDir, rel.Replace("/"c, "\"c))
                            If File.Exists(full) Then
                                Dim ft As DateTime = File.GetLastWriteTime(full)
                                If ft > bestTime Then
                                    bestTime = ft
                                    best = full
                                End If
                            End If
                        End If
                    End If
                Catch
                End Try
            Next
        Next
        If best = "" Then hint = "没找到视频壁纸：请在 Wallpaper Engine 里订阅一个视频壁纸，或点「选择视频文件」。"
        Return best
    End Function

    Public Class WeVideoItem
        Public Title As String
        Public VideoPath As String
        Public PreviewPath As String
    End Class

    ' 列出本机 Wallpaper Engine（创意工坊 431960）里所有可播放的视频壁纸，按修改时间倒序
    Public Function ListWeVideos() As List(Of WeVideoItem)
        Dim result As New List(Of WeVideoItem)()
        Dim seen As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
        Dim roots As New List(Of String)
        Dim env As String = Environment.GetEnvironmentVariable("PCL_WE_ROOT")
        If Not String.IsNullOrWhiteSpace(env) Then roots.Add(env)
        Try
            Dim steam As Object = Microsoft.Win32.Registry.GetValue("HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", Nothing)
            If steam IsNot Nothing Then roots.Add(Path.Combine(steam.ToString(), "steamapps\workshop\content\431960"))
        Catch
        End Try
        For Each drive In {"C", "D", "E", "F"}
            roots.Add(drive & ":\SteamLibrary\steamapps\workshop\content\431960")
            roots.Add(drive & ":\Steam\steamapps\workshop\content\431960")
            roots.Add(drive & ":\Program Files (x86)\Steam\steamapps\workshop\content\431960")
        Next
        For Each wpRoot As String In roots
            If Not System.IO.Directory.Exists(wpRoot) Then Continue For
            For Each wpDir As String In System.IO.Directory.GetDirectories(wpRoot)
                Try
                    Dim pj As String = Path.Combine(wpDir, "project.json")
                    If Not File.Exists(pj) Then Continue For
                    Dim jo As JObject = JObject.Parse(File.ReadAllText(pj))
                    If jo("type")?.ToString() <> "video" Then Continue For
                    Dim rel As String = If(jo("file")?.ToString(), "")
                    If String.IsNullOrWhiteSpace(rel) Then Continue For
                    Dim full As String = Path.Combine(wpDir, rel.Replace("/"c, "\"c))
                    If Not File.Exists(full) Then Continue For
                    Try
                        If Not seen.Add(Path.GetFileName(full).ToLowerInvariant() & "|" & New FileInfo(full).Length) Then Continue For
                    Catch
                        Continue For
                    End Try
                    Dim item As New WeVideoItem With {.Title = If(jo("title")?.ToString(), Path.GetFileName(wpDir)), .VideoPath = full}
                    Dim pv As String = If(jo("preview")?.ToString(), "")
                    If Not String.IsNullOrWhiteSpace(pv) Then
                        Dim pvFull As String = Path.Combine(wpDir, pv.Replace("/"c, "\"c))
                        If File.Exists(pvFull) Then item.PreviewPath = pvFull
                    End If
                    If String.IsNullOrWhiteSpace(item.PreviewPath) Then
                        For Each ext In {"preview.jpg", "preview.png", "preview.gif"}
                            Dim pv2 As String = Path.Combine(wpDir, ext)
                            If File.Exists(pv2) Then item.PreviewPath = pv2 : Exit For
                        Next
                    End If
                    result.Add(item)
                Catch
                End Try
            Next
        Next
        result.Sort(Function(a, b) File.GetLastWriteTime(b.VideoPath).CompareTo(File.GetLastWriteTime(a.VideoPath)))
        Return result
    End Function

    ' 只调视频层的透明度，不重载视频
    Public Sub ApplyOpacity()
        If FrmMain Is Nothing OrElse FrmMain.MediaEasyWall Is Nothing Then Return
        Try
            Dim op As Double = Math.Max(0.2, Math.Min(1, Settings.Get(Of Integer)("EasyWallpaperOpacity") / 100.0))
            FrmMain.MediaEasyWall.Opacity = op
            If FrmMain.ImgEasyWallImage IsNot Nothing Then FrmMain.ImgEasyWallImage.Opacity = op
        Catch
        End Try
    End Sub

    Public Sub OnOpacityChanged(Value As Object)
        ApplyOpacity()
    End Sub

    Private Function CurrentVideo() As String
        Dim mode As Integer = Settings.Get(Of Integer)("EasyWallpaperMode")
        Select Case mode
            Case ModeWe
                Return FindWeVideo(LastHint)
            Case ModeFile
                Dim f As String = Settings.Get(Of String)("EasyWallpaperFile")
                If String.IsNullOrWhiteSpace(f) OrElse Not File.Exists(f) Then
                    LastHint = "选中的视频文件不见了，请重新选择。"
                    Return ""
                End If
                Return f
            Case Else
                Return ""
        End Select
    End Function

    Public Function IsOn() As Integer
        Return Settings.Get(Of Integer)("EasyWallpaperMode")
    End Function
    Private Sub SetTint(strength As Integer)
        Dim r As WpfRect = FrmMain.RectEasyWallTint
        If strength <= 0 Then
            r.Visibility = Visibility.Collapsed
            Return
        End If
        r.Visibility = Visibility.Visible
        If EasySkin.DarkNow Then
            r.Fill = New SolidColorBrush(Color.FromArgb(strength, &H10, &H10, &H14))
        Else
            r.Fill = New SolidColorBrush(Color.FromArgb(CByte(strength / 3), 255, 255, 255))
        End If
    End Sub
    Private GifTimer As System.Windows.Threading.DispatcherTimer
    Private GifBmp As System.Drawing.Bitmap
    Private GifFrameCount As Integer = 0
    Private GifFrameIndex As Integer = 0
    Private GifFrameDelays As Integer()

    ' 把 GDI+ 当前帧转成 WPF 位图（格式必须一致：PArgb <-> Pbgra32）
    Private Function BitmapToSource(bmp As System.Drawing.Bitmap) As BitmapSource
        Dim rect As New System.Drawing.Rectangle(0, 0, bmp.Width, bmp.Height)
        Dim data As System.Drawing.Imaging.BitmapData = bmp.LockBits(rect, System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppPArgb)
        Try
            Dim stride As Integer = data.Stride
            Dim buf As Byte() = New Byte(Math.Abs(stride) * bmp.Height - 1) {}
            System.Runtime.InteropServices.Marshal.Copy(data.Scan0, buf, 0, buf.Length)
            Dim src As BitmapSource = BitmapSource.Create(bmp.Width, bmp.Height, 96, 96, PixelFormats.Pbgra32, Nothing, buf, Math.Abs(stride))
            src.Freeze()
            Return src
        Finally
            bmp.UnlockBits(data)
        End Try
    End Function

    ' 释放动图/静态图壁纸资源
    Public Sub StopImage()
        Try
            If GifTimer IsNot Nothing Then GifTimer.Stop() : GifTimer = Nothing
        Catch
        End Try
        Try
            If GifBmp IsNot Nothing Then GifBmp.Dispose() : GifBmp = Nothing
        Catch
        End Try
        GifFrameCount = 0
        GifFrameIndex = 0
        If FrmMain IsNot Nothing AndAlso FrmMain.ImgEasyWallImage IsNot Nothing Then
            FrmMain.ImgEasyWallImage.Source = Nothing
            FrmMain.ImgEasyWallImage.Visibility = Visibility.Collapsed
        End If
    End Sub

    ' 应用图片壁纸：GIF 动图逐帧播放，其他格式交给 WPF 解码（PNG/JPG/BMP/WebP 等）
    Private Sub ApplyImage(imgPath As String)
        Dim ext As String = System.IO.Path.GetExtension(imgPath).ToLowerInvariant()
        Dim host As Image = FrmMain.ImgEasyWallImage
        Dim op As Double = Math.Max(0.2, Math.Min(1, Settings.Get(Of Integer)("EasyWallpaperOpacity") / 100.0))
        host.Opacity = op
        If ext = ".gif" Then
            Try
                Dim bmp As New System.Drawing.Bitmap(imgPath)
                Dim fd As New System.Drawing.Imaging.FrameDimension(bmp.FrameDimensionsList(0))
                Dim count As Integer = bmp.GetFrameCount(fd)
                If count > 1 Then
                    GifBmp = bmp
                    GifFrameCount = count
                    GifFrameIndex = 0
                    Dim delays As New List(Of Integer)
                    Try
                        Dim prop As System.Drawing.Imaging.PropertyItem = bmp.GetPropertyItem(&H5100)
                        For i As Integer = 0 To count - 1
                            Dim v As Integer = BitConverter.ToInt32(prop.Value, i * 4) * 10
                            delays.Add(If(v < 20, 100, v))
                        Next
                    Catch
                        For i As Integer = 0 To count - 1 : delays.Add(100) : Next
                    End Try
                    GifFrameDelays = delays.ToArray()
                    bmp.SelectActiveFrame(fd, 0)
                    host.Source = BitmapToSource(bmp)
                    host.Visibility = Visibility.Visible
                    GifTimer = New System.Windows.Threading.DispatcherTimer With {.Interval = TimeSpan.FromMilliseconds(GifFrameDelays(0))}
                    AddHandler GifTimer.Tick,
                        Sub()
                            Try
                                If GifBmp Is Nothing OrElse IsOn() <> ModeImage Then Return
                                GifFrameIndex = (GifFrameIndex + 1) Mod GifFrameCount
                                Dim fdim As New System.Drawing.Imaging.FrameDimension(GifBmp.FrameDimensionsList(0))
                                GifBmp.SelectActiveFrame(fdim, GifFrameIndex)
                                FrmMain.ImgEasyWallImage.Source = BitmapToSource(GifBmp)
                                GifTimer.Interval = TimeSpan.FromMilliseconds(GifFrameDelays(Math.Min(GifFrameIndex, GifFrameDelays.Length - 1)))
                            Catch
                            End Try
                        End Sub
                    GifTimer.Start()
                    Return
                End If
                bmp.Dispose()
            Catch ex As Exception
                Logger.Warn("GIF 壁纸解析失败，改用静态图：" & ex.Message)
            End Try
        End If
        ' 静态图或单帧 GIF
        Dim bi As New BitmapImage()
        bi.BeginInit()
        bi.CacheOption = BitmapCacheOption.OnLoad
        bi.UriSource = New Uri(imgPath)
        bi.EndInit()
        bi.Freeze()
        host.Source = bi
        host.Visibility = Visibility.Visible
    End Sub

    Private MediaReady As Boolean = False

    ' 绑定视频事件：打开即播、播完循环、失败给提示
    Public Sub EnsureMediaReady()
        If MediaReady Then Return
        If FrmMain Is Nothing OrElse FrmMain.MediaEasyWall Is Nothing Then Return
        MediaReady = True
        Try
            AddHandler FrmMain.MediaEasyWall.MediaOpened,
                Sub()
                    Try
                        If IsOn() = ModeWe OrElse IsOn() = ModeFile Then FrmMain.MediaEasyWall.Play()
                    Catch
                    End Try
                End Sub
            AddHandler FrmMain.MediaEasyWall.MediaEnded,
                Sub()
                    Try
                        FrmMain.MediaEasyWall.Position = TimeSpan.Zero
                        FrmMain.MediaEasyWall.Play()
                    Catch
                    End Try
                End Sub
            AddHandler FrmMain.MediaEasyWall.MediaFailed,
                Sub(s, e)
                    Try
                        LastHint = "视频播放失败：" & If(e.ErrorException Is Nothing, "无法解码", e.ErrorException.Message)
                    Catch
                    End Try
                End Sub
        Catch ex As Exception
            Logger.Warn("绑定壁纸视频事件失败：" & ex.Message)
        End Try
    End Sub

    Public Sub Apply()
        If FrmMain Is Nothing OrElse FrmMain.PanForm Is Nothing Then Return
        EnsureMediaReady()
        Try
            Dim mode As Integer = Settings.Get(Of Integer)("EasyWallpaperMode")
            Logger.Info("壁纸应用：mode=" & mode & " dark=" & EasySkin.DarkNow.ToString())
            Dim media As MediaElement = FrmMain.MediaEasyWall
            StopMedia()
            StopImage()
            If mode = ModeOff Then
                LastHint = ""
                SetTint(0)
                If FrmMain.RectLeftBackground IsNot Nothing Then
                    FrmMain.RectLeftBackground.Fill = CType(Application.Current.Resources("ColorBrushBackgroundTransparentSidebar"), Brush)
                End If
                If FrmMain.ImgBack IsNot Nothing Then
                    FrmMain.ImgBack.Background = Nothing
                    FrmMain.ImgBack.Visibility = Visibility.Collapsed
                    FrmMain.ImgBack.Opacity = 1
                    FrmMain.ImgBack.Effect = Nothing
                End If
                '交还给 PCL 自己的背景与我们的主题/深色逻辑
                FrmMain.UpdateBackgroundAndTitleBar()
                EasySkin.Apply()
                Return
            End If
            If mode = ModeDesktop Then
                Dim img As String = GetDesktopWallpaper()
                If img <> "" Then
                    Dim bmp As New BitmapImage()
                    bmp.BeginInit()
                    bmp.CacheOption = BitmapCacheOption.OnLoad
                    bmp.UriSource = New Uri(img)
                    bmp.EndInit()
                    Dim brush As New ImageBrush(bmp) With {.Stretch = Stretch.UniformToFill}
                    FrmMain.ImgBack.Background = brush
                    FrmMain.ImgBack.Opacity = 1
                    FrmMain.ImgBack.Effect = Nothing
                    FrmMain.ImgBack.Visibility = Visibility.Visible
                End If
                Logger.Info("壁纸应用：desktop=" & img & " exists=" & File.Exists(img).ToString())
                LastHint = If(img = "", "没读到桌面壁纸，已退回纯色背景。", "")
                FrmMain.PanForm.Background = Nothing
                SetTint(If(EasySkin.DarkNow, &H9E, &H38))
                SetSidebarScrim(True)
                Logger.Info("壁纸应用：ImgBack vis=" & FrmMain.ImgBack.Visibility.ToString() & " op=" & FrmMain.ImgBack.Opacity.ToString() & " brush=" & If(FrmMain.ImgBack.Background Is Nothing, "null", "set"))
                Return
            End If
            If mode = ModeImage Then
                Dim ip As String = Settings.Get(Of String)("EasyWallpaperImage")
                FrmMain.PanForm.Background = Nothing
                media.Visibility = Visibility.Collapsed
                If String.IsNullOrWhiteSpace(ip) OrElse Not File.Exists(ip) Then
                    LastHint = "还没选择壁纸图片，请在个性化里点「选择图片…」。"
                    SetTint(0)
                    Return
                End If
                ApplyImage(ip)
                LastHint = ""
                SetTint(If(EasySkin.DarkNow, &H9E, &H38))
                SetSidebarScrim(True)
                Return
            End If
            Dim video As String = CurrentVideo()
            WeVideo = video
            If video = "" Then
                FrmMain.PanForm.Background = MakeOverlay(0)
                Return
            End If
            FrmMain.ImgBack.Background = Nothing
            FrmMain.ImgBack.Visibility = Visibility.Collapsed
            media.Visibility = Visibility.Visible
            media.Opacity = Math.Max(0.25, Settings.Get(Of Integer)("EasyWallpaperOpacity") / 100.0)
            media.Source = New Uri(video)
            media.IsMuted = True
            media.Volume = 0
            media.LoadedBehavior = MediaState.Manual
            media.Position = TimeSpan.Zero
            media.Play()
            'Manual 模式下个别机器 Source 刚设好时 Play 会被忽略，下一帧再补一次
            FrmMain.Dispatcher.BeginInvoke(New Action(
                Sub()
                    Try
                        If Not IsNothing(FrmMain) AndAlso Not IsNothing(FrmMain.MediaEasyWall) AndAlso (IsOn() = ModeWe OrElse IsOn() = ModeFile) Then
                            FrmMain.MediaEasyWall.Play()
                        End If
                    Catch
                    End Try
                End Sub))
            FrmMain.PanForm.Background = Nothing
            SetTint(If(EasySkin.DarkNow, &H9E, &H38))
            SetSidebarScrim(True)
        Catch ex As Exception
            Logger.Warn("壁纸应用失败：" & ex.Message)
            LastHint = "壁纸应用失败：" & ex.Message
        End Try
    End Sub

    Private Sub SetSidebarScrim(Enable As Boolean)
        If FrmMain Is Nothing OrElse FrmMain.RectLeftBackground Is Nothing Then Return
        If Not Enable Then Return
        If EasySkin.DarkNow Then
            FrmMain.RectLeftBackground.Fill = New SolidColorBrush(Color.FromArgb(&H99, &H10, &H10, &H14))
        Else
            FrmMain.RectLeftBackground.Fill = New SolidColorBrush(Color.FromArgb(&H66, 255, 255, 255))
        End If
    End Sub

    Private Function MakeOverlay(alpha As Integer) As Brush
        If alpha <= 0 Then Return Nothing
        Dim dark As Boolean = EasySkin.DarkNow
        If dark Then Return New SolidColorBrush(Color.FromArgb(&H90, &H1B, &H1B, &H1F))
        Return New SolidColorBrush(Color.FromArgb(&H60, 255, 255, 255))
    End Function

    Public Sub StopMedia()
        If FrmMain Is Nothing OrElse FrmMain.MediaEasyWall Is Nothing Then Return
        Try
            FrmMain.MediaEasyWall.Stop()
            FrmMain.MediaEasyWall.Source = Nothing
            FrmMain.MediaEasyWall.Visibility = Visibility.Collapsed
        Catch
        End Try
    End Sub

    ''' <summary>壁纸模式切换或重新应用（由设置 UI 调用）。</summary>
    Public Sub Refresh()
        Apply()
        If FrmMain IsNot Nothing AndAlso FrmMain.IsLoaded Then FrmMain.UpdateBackgroundAndTitleBar()
        EasySkin.Apply()
    End Sub

End Module
