Imports System.IO

' 游戏设置预设：把一个版本的 options.txt 存成「预设」，之后可套用到任意版本。
Public Module EasyPreset

    Public ReadOnly Property PresetFolder As String
        Get
            Return Path.Combine(Path.GetDirectoryName(Reflection.Assembly.GetExecutingAssembly().Location), "PCL", "presets")
        End Get
    End Property

    Private Sub EnsureFolder()
        If Not Directory.Exists(PresetFolder) Then Directory.CreateDirectory(PresetFolder)
    End Sub

    Public Function ListPresets() As List(Of String)
        Dim Result As New List(Of String)
        Try
            EnsureFolder()
            For Each F In Directory.GetFiles(PresetFolder, "*.txt")
                Result.Add(Path.GetFileNameWithoutExtension(F))
            Next
        Catch ex As Exception
            Logger.Error(ex, "读取设置预设列表失败")
        End Try
        Result.Sort()
        Return Result
    End Function

    Public Function NextPresetName() As String
        Dim Names = ListPresets()
        Dim i = 1
        While Names.Contains("预设 " & i)
            i += 1
        End While
        Return "预设 " & i
    End Function

    Public Function SavePreset(PresetName As String, OptionsFile As String) As String
        Try
            If String.IsNullOrWhiteSpace(PresetName) Then Return "预设名不能为空"
            EnsureFolder()
            If Not File.Exists(OptionsFile) Then Return "这个版本还没有 options.txt，先进一次游戏再来保存"
            File.Copy(OptionsFile, Path.Combine(PresetFolder, PresetName & ".txt"), True)
            Return ""
        Catch ex As Exception
            Logger.Error(ex, "保存设置预设失败")
            Return ex.Message
        End Try
    End Function

    Public Function ApplyPreset(PresetName As String, TargetOptionsFile As String) As String
        Try
            Dim Src = Path.Combine(PresetFolder, PresetName & ".txt")
            If Not File.Exists(Src) Then Return "预设不存在"
            If File.Exists(TargetOptionsFile) Then File.Copy(TargetOptionsFile, TargetOptionsFile & ".bak", True)
            File.Copy(Src, TargetOptionsFile, True)
            IniClearCache(TargetOptionsFile)
            Return ""
        Catch ex As Exception
            Logger.Error(ex, "套用设置预设失败")
            Return ex.Message
        End Try
    End Function

    Public Function DeletePreset(PresetName As String) As String
        Try
            Dim F = Path.Combine(PresetFolder, PresetName & ".txt")
            If File.Exists(F) Then File.Delete(F)
            Return ""
        Catch ex As Exception
            Return ex.Message
        End Try
    End Function

End Module
