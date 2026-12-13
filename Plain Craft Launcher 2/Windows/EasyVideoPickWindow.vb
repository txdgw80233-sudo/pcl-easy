Imports System.IO
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Media
Imports System.Windows.Media.Imaging

Namespace Windows
    ''' <summary>选择要播放的视频壁纸：列出本机 Wallpaper Engine 视频，或自己挑文件。</summary>
    Public Class EasyVideoPickWindow
        Inherits Window

        Public Property SelectedVideo As String = ""
        Public Property Confirmed As Boolean = False

        Private ReadOnly ListBoxItems As New StackPanel
        Private ReadOnly PreviewImage As New Image With {.Stretch = Stretch.UniformToFill}
        Private ReadOnly TitleText As New TextBlock With {.FontSize = 15, .FontWeight = FontWeights.SemiBold}
        Private ReadOnly PathText As New TextBlock With {.FontSize = 11, .TextWrapping = TextWrapping.Wrap}
        Private ReadOnly OkButton As MyButton
        Private ReadOnly TipText As New TextBlock With {.TextWrapping = TextWrapping.Wrap, .Margin = New Thickness(0, 0, 0, 10)}

        Private Items As New List(Of EasyWallpaper.WeVideoItem)
        Private Current As EasyWallpaper.WeVideoItem

        Public Sub New()
            Me.Title = "选择视频壁纸"
            Me.Width = 640
            Me.Height = 460
            Me.WindowStartupLocation = WindowStartupLocation.CenterOwner
            Me.ResizeMode = ResizeMode.NoResize
            Me.ShowInTaskbar = False
            Me.SetResourceReference(Window.BackgroundProperty, "ColorBrushDialog")

            Dim root As New DockPanel With {.Margin = New Thickness(20, 14, 20, 16), .LastChildFill = True}

            TipText.Text = "正在读取 Wallpaper Engine 视频壁纸……"
            TipText.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrushGray2")
            DockPanel.SetDock(TipText, Dock.Top)
            root.Children.Add(TipText)

            Dim btns As New StackPanel With {.Orientation = Orientation.Horizontal, .HorizontalAlignment = HorizontalAlignment.Right, .Margin = New Thickness(0, 12, 0, 0)}
            Dim browse As New MyButton With {.Text = "选择本地视频…", .Height = 34, .Margin = New Thickness(0, 0, 10, 0)}
            Dim cancel As New MyButton With {.Text = "取消", .Width = 90, .Height = 34, .Margin = New Thickness(0, 0, 10, 0)}
            OkButton = New MyButton With {.Text = "确定", .Width = 90, .Height = 34, .ColorType = MyButton.ColorState.Highlight, .IsEnabled = False}
            btns.Children.Add(browse)
            btns.Children.Add(cancel)
            btns.Children.Add(OkButton)
            DockPanel.SetDock(btns, Dock.Bottom)
            root.Children.Add(btns)

            Dim body As New Grid()
            body.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(330)})
            body.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(14)})
            body.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(1, GridUnitType.Star)})

            Dim listBorder As New Border With {.CornerRadius = New CornerRadius(8), .BorderThickness = New Thickness(1), .Padding = New Thickness(6)}
            listBorder.SetResourceReference(Border.BorderBrushProperty, "ColorBrushGray5")
            Dim scroll As New ScrollViewer With {.VerticalScrollBarVisibility = ScrollBarVisibility.Auto, .Content = ListBoxItems}
            listBorder.Child = scroll
            body.Children.Add(listBorder)

            Dim right As New StackPanel With {.Margin = New Thickness(0, 4, 0, 0)}
            Dim previewBorder As New Border With {.Height = 150, .CornerRadius = New CornerRadius(8), .BorderThickness = New Thickness(1), .Child = PreviewImage}
            previewBorder.SetResourceReference(Border.BorderBrushProperty, "ColorBrushGray5")
            right.Children.Add(previewBorder)
            TitleText.Margin = New Thickness(0, 10, 0, 4)
            TitleText.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrush1")
            right.Children.Add(TitleText)
            PathText.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrushGray2")
            right.Children.Add(PathText)
            Grid.SetColumn(right, 2)
            body.Children.Add(right)

            root.Children.Add(body)
            Me.Content = root

            AddHandler OkButton.Click,
                Sub()
                    If Current Is Nothing Then Return
                    SelectedVideo = Current.VideoPath
                    Confirmed = True
                    Me.Close()
                End Sub
            AddHandler cancel.Click, Sub() Me.Close()
            AddHandler browse.Click,
                Sub()
                    Dim dlg As New Microsoft.Win32.OpenFileDialog With {.Filter = "视频文件|*.mp4;*.webm;*.wmv;*.avi;*.mkv;*.mov|所有文件|*.*", .Title = "选择视频壁纸"}
                    If dlg.ShowDialog(Me) = True Then
                        SelectedVideo = dlg.FileName
                        Confirmed = True
                        Me.Close()
                    End If
                End Sub

            LoadItems()
        End Sub

        Private Sub LoadItems()
            Try
                Items = EasyWallpaper.ListWeVideos()
            Catch ex As Exception
                Items = New List(Of EasyWallpaper.WeVideoItem)
                Logger.Warn("读取视频壁纸列表失败：" & ex.Message)
            End Try
            ListBoxItems.Children.Clear()
            TipText.Text = "共找到 " & Items.Count & " 个视频壁纸（Wallpaper Engine 创意工坊）。也可以直接选一个本地视频文件。"
            If Items.Count = 0 Then
                Dim empty As New TextBlock With {.Text = "没找到 Wallpaper Engine 视频壁纸。可以点右下角「选择本地视频…」直接选文件。", .TextWrapping = TextWrapping.Wrap, .Margin = New Thickness(6)}
                empty.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrushGray2")
                ListBoxItems.Children.Add(empty)
                Return
            End If
            For Each it As EasyWallpaper.WeVideoItem In Items
                Dim btn As New MyButton With {.Text = it.Title, .Height = 34, .Margin = New Thickness(0, 2, 0, 2), .HorizontalAlignment = HorizontalAlignment.Stretch}
                Dim captured As EasyWallpaper.WeVideoItem = it
                AddHandler btn.Click, Sub() SelectItem(captured)
                ListBoxItems.Children.Add(btn)
            Next
            SelectItem(Items(0))
        End Sub

        Private Sub SelectItem(it As EasyWallpaper.WeVideoItem)
            Current = it
            OkButton.IsEnabled = True
            TitleText.Text = it.Title
            PathText.Text = it.VideoPath
            PreviewImage.Source = Nothing
            Try
                If Not String.IsNullOrWhiteSpace(it.PreviewPath) AndAlso File.Exists(it.PreviewPath) Then
                    Dim bmp As New BitmapImage()
                    bmp.BeginInit()
                    bmp.CacheOption = BitmapCacheOption.OnLoad
                    bmp.UriSource = New Uri(it.PreviewPath)
                    bmp.EndInit()
                    PreviewImage.Source = bmp
                End If
            Catch
            End Try
        End Sub
    End Class
End Namespace
