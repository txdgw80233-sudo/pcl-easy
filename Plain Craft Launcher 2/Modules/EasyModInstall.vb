Imports System.IO
Imports Newtonsoft.Json.Linq

''' <summary>
''' 一键安装 Mod 及其前置依赖：只下缺的，已装过的跳过。
''' </summary>
Public Module EasyModInstall

    Private Const RecordFileName As String = ".pcl-installed.json"
    Private Const MaxDepth As Integer = 3

    ''' <summary>
    ''' 资源详情页点条目时调用。
    ''' </summary>
    Public Sub InstallOneClick(Project As ResourceProject, File As ResourceVersion)
        Try
            Dim Inst = McInstanceSelected
            If Inst Is Nothing Then
                Hint("请先在「启动」页选一个游戏版本，再来这里点安装。", HintType.Blue)
                Return
            End If
            If Not Inst.IsLoaded Then Inst.Load()

            Dim VanillaName As String = Inst.Version.VanillaName
            If File.GameVersions.Count > 0 AndAlso Not File.GameVersions.Any(Function(v) v = VanillaName) Then
                Hint($"这个 Mod 没有 {VanillaName} 的版本，点条目右侧的「另存为」可以手动保存。", HintType.Blue)
                Return
            End If
            Dim LoaderOk As Boolean = File.ModLoaders = ModLoaders.None OrElse File.ModLoaders.Flags.Intersect(Inst.Version.ModLoaders.Flags).Any
            If Not LoaderOk Then
                Hint("这个 Mod 的加载器和当前版本对不上，比如 Fabric 的 Mod 放进了 Forge 整合包。", HintType.Blue)
                Return
            End If

            Hint($"正在检查「{Project.TranslatedName}」的前置……")
            RunInNewThread(
                Sub()
                    Try
                        Dim ModsFolder As String = Inst.PathIndie & "mods\"
                        DirectoryUtils.Create(ModsFolder)
                        Dim Records = LoadRecords(ModsFolder)
                        Dim Plan As New List(Of NetFile)
                        Dim Added As New List(Of KeyValuePair(Of String, String))
                        Dim Missing As New List(Of String)
                        AddFile(Plan, Added, File, ModsFolder, Records, Project.Id)
                        CollectDependencies(File, Project.Platform, ModsFolder, Records, Plan, Added, Missing, 0)
                        If Plan.Count = 0 Then
                            RunInUi(
                                Sub()
                                    If Missing.Count > 0 Then
                                        ShowMissing(Missing, Project.TranslatedName)
                                    Else
                                        Hint("这个 Mod 和它的前置都已经装好了，不用再下。", HintType.Green)
                                    End If
                                End Sub)
                            Return
                        End If
                        RunInUi(Sub() StartDownload(Plan, Added, Missing, ModsFolder, Records, Project.TranslatedName))
                    Catch ex As Exception
                        Logger.Error(ex, "一键安装 Mod 失败")
                        RunInUi(Sub() Hint("检查前置时出错：" & ex.Message, HintType.Red))
                    End Try
                End Sub)
        Catch ex As Exception
            Logger.Error(ex, "一键安装 Mod 失败")
        End Try
    End Sub

    ''' <summary>
    ''' 递归收集前置。
    ''' </summary>
    Private Sub CollectDependencies(File As ResourceVersion, Platform As ResourcePlatforms, ModsFolder As String,
                                    Records As JObject, Plan As List(Of NetFile), Added As List(Of KeyValuePair(Of String, String)),
                                    Missing As List(Of String), Depth As Integer)
        If Depth >= MaxDepth OrElse File.Dependencies.Count = 0 Then Return
        For Each DepId In File.Dependencies
            If Records.ContainsKey(DepId) Then
                Logger.Info($"[Mod安装] 前置已装过，跳过：{DepId}")
                Continue For
            End If
            Dim DepProject As ResourceProject = Nothing
            Dim ProjectQueryFailed As Boolean = False
            Try
                DepProject = ResourceProject.FromProjectId(DepId, Platform)
            Catch ex As Exception
                Logger.Warn(ex, $"获取前置 {DepId} 的项目信息失败")
                ProjectQueryFailed = True
            End Try
            If DepProject Is Nothing Then
                Logger.Warn($"找不到前置项目 {DepId}，跳过")
                If ProjectQueryFailed Then
                    Missing.Add($"项目 {DepId}（网络查询失败，稍后重试）")
                Else
                    Missing.Add($"项目 {DepId}（查不到，可能已下架或在另一个平台）")
                End If
                Continue For
            End If
            Dim DepVersions As List(Of ResourceVersion) = Nothing
            Dim VersionsQueryFailed As Boolean = False
            Try
                DepVersions = ResourceVersion.FromProjectId(DepId, Platform, LoadDependencies:=False)
            Catch ex As Exception
                Logger.Warn(ex, $"获取前置 {DepId} 的版本列表失败")
                VersionsQueryFailed = True
            End Try
            Dim DepFile = PickVersion(DepVersions)
            If DepFile Is Nothing Then
                Logger.Warn($"前置「{DepProject.TranslatedName}」没有适合当前游戏版本的版本，跳过")
                If VersionsQueryFailed Then
                    Missing.Add($"{DepProject.TranslatedName}（版本列表查询失败，稍后重试）")
                Else
                    Missing.Add($"{DepProject.TranslatedName}（没有 {McInstanceSelected.Version.VanillaName} 的版本）")
                End If
                Continue For
            End If
            AddFile(Plan, Added, DepFile, ModsFolder, Records, DepProject.Id)
            CollectDependencies(DepFile, Platform, ModsFolder, Records, Plan, Added, Missing, Depth + 1)
        Next
    End Sub

    ''' <summary>
    ''' 挑选与当前游戏版本最匹配的版本（优先正式版、最新）。
    ''' </summary>
    Private Function PickVersion(Versions As List(Of ResourceVersion)) As ResourceVersion
        If Versions Is Nothing OrElse Versions.Count = 0 Then Return Nothing
        Dim Inst = McInstanceSelected
        If Inst Is Nothing Then Return Nothing
        Dim VanillaName As String = Inst.Version.VanillaName
        Dim Candidates = Versions.Where(
            Function(v)
                Dim VersionOk As Boolean = v.GameVersions.Count = 0 OrElse v.GameVersions.Any(Function(g) g = VanillaName)
                Dim LoaderOk As Boolean = v.ModLoaders = ModLoaders.None OrElse v.ModLoaders.Flags.Intersect(Inst.Version.ModLoaders.Flags).Any
                Return VersionOk AndAlso LoaderOk
            End Function).ToList()
        If Candidates.Count = 0 Then Return Nothing
        Return Candidates.OrderByDescending(Function(v) If(v.ReleaseType = ResourceVersion.ReleaseTypes.Release, 1, 0)).ThenByDescending(Function(v) v.ReleaseDate).First()
    End Function

    ''' <summary>
    ''' 把一个文件加入下载清单（已装则跳过）。
    ''' </summary>
    Private Sub AddFile(Plan As List(Of NetFile), Added As List(Of KeyValuePair(Of String, String)), File As ResourceVersion,
                        ModsFolder As String, Records As JObject, ProjectId As String)
        If Records.ContainsKey(ProjectId) Then
            Dim RecordedName As String = Records(ProjectId).ToString()
            If RecordedName <> "" AndAlso FileUtils.Exists(ModsFolder & RecordedName) Then
                Logger.Info($"[Mod安装] 已装过，跳过：{ProjectId}")
                Return
            End If
            Logger.Info($"[Mod安装] 记录里说装过，但文件不在了，重新装：{ProjectId}")
            Records.Remove(ProjectId)
        End If
        Dim Target As String = ModsFolder & File.FileName
        If FileUtils.Exists(Target) Then
            Logger.Info($"[Mod安装] 目标文件已存在，跳过：{File.FileName}")
            Added.Add(New KeyValuePair(Of String, String)(ProjectId, File.FileName))
            Return
        End If
        For Each Existing In Plan
            If IO.Path.GetFileName(Existing.LocalPath) = File.FileName Then Return
        Next
        Plan.Add(File.ToNetFile(ModsFolder))
        Added.Add(New KeyValuePair(Of String, String)(ProjectId, File.FileName))
    End Sub

    Private Sub StartDownload(Plan As List(Of NetFile), Added As List(Of KeyValuePair(Of String, String)),
                              Missing As List(Of String), ModsFolder As String, Records As JObject, ProjectName As String)
        Dim Names = Added.Select(Function(k) k.Value).ToList()
        Dim DownloadTask As New LoaderDownload($"下载 Mod 与前置（{Plan.Count} 个文件）", Plan) With {.ProgressWeight = 10, .Block = True}
        Dim Loader As New LoaderCombo(Of String)(DownloadTask.Name, {DownloadTask})
        AddHandler Loader.OnStateChangedUi,
            Sub(MyLoader As LoaderBase, NewState As LoadState, OldState As LoadState)
                Select Case NewState
                    Case LoadState.Finished
                        Try
                            For Each Pair In Added
                                Records(Pair.Key) = Pair.Value
                            Next
                            FileUtils.Write(ModsFolder & RecordFileName, Records.ToString())
                        Catch ex As Exception
                            Logger.Error(ex, "记录已安装 Mod 失败")
                        End Try
                        Hint($"装好了：{Names.Join("、")}。进游戏就能用。", HintType.Green)
                        If Missing.Count > 0 Then ShowMissing(Missing, ProjectName)
                    Case LoadState.Failed
                        Hint("下载失败：" & MyLoader.Error.GetDisplay(False) & "，多半是网络连不上 Modrinth。", HintType.Red)
                End Select
            End Sub
        Loader.Start()
        LoaderTaskbarAdd(Loader)
        FrmMain.PageChange(FormMain.PageType.TaskManager)
    End Sub

    ''' <summary>
    ''' 列出没找到/没装成的前置。
    ''' </summary>
    Private Sub ShowMissing(Missing As List(Of String), ProjectName As String)
        Try
            Dim Lines As New List(Of String)
            Lines.Add($"「{ProjectName}」有 {Missing.Count} 个前置没装上：")
            Lines.Add("")
            For Each Item In Missing
                Lines.Add("· " & Item)
            Next
            Lines.Add("")
            Lines.Add("可以到对应前置的 Mod 详情页手动装，或者换一个支持当前游戏版本的版本。")
            Logger.Warn($"前置未装齐：{Missing.Join("；")}")
            MyMsgBox(Lines.Join(vbCrLf), "前置没找到", "知道了")
        Catch ex As Exception
            Logger.Error(ex, "显示前置缺失提示失败")
        End Try
    End Sub

    Private Function LoadRecords(ModsFolder As String) As JObject
        Dim Path As String = ModsFolder & RecordFileName
        If Not FileUtils.Exists(Path) Then Return New JObject()
        Try
            Return JObject.Parse(IO.File.ReadAllText(Path))
        Catch ex As Exception
            Logger.Warn(ex, "读取已安装 Mod 记录失败，按未安装处理")
            Return New JObject()
        End Try
    End Function

End Module
