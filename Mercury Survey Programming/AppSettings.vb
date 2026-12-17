Imports System
Imports System.Collections.Generic
Imports System.Globalization
Imports System.IO
Imports System.Linq
Imports System.Reflection
Imports System.Security.Cryptography
Imports System.Text.RegularExpressions
Imports System.Text
Imports System.Threading.Tasks

Public Class AppSettings
    Private Const DefaultDimensionsRepositoryHost As String = "dimensions5.mercuryanalytics.com"
    Private Const DefaultClassicRepositoryUrl As String = "https://github.com/praneetpant/SHELL5.git"
    Private Const DefaultModernRepositoryUrl As String = "https://github.com/praneetpant/Templates2026.git"
    Private Const DefaultClassicOldMddName As String = "SHELL5"
    Private Const DefaultModernOldMddName As String = "SHELL2026"
    Private Const DefaultRepositoryBranch As String = "main"
    Private Const DefaultSuperUser As String = "praneetp"
    Private Const SharedConfigurationRepositoryUrl As String = "https://github.com/praneetpant/setupshared.git"
    Private Const SharedConfigurationBranch As String = "main"
    Private Const SuperUsersRepositoryPath As String = "superusers.json"
    Private Const UserLoginLogRepositoryPath As String = "user-logins.json"
    Private Const RepositoryMappingsRepositoryPath As String = "repositories.json"
    Private Const UploadLockRepositoryPath As String = "upload-lock.json"
    Private Const UploadLockRetryMinutes As Integer = 5
    Private Const UploadLockStaleMinutes As Integer = 60
    Private Const SharedConfigurationTokenFileName As String = "shared-config-token.txt"
    Private Const RequiredSaveRootFolderName As String = "Mercury Survey Programming"
    Private Const SharedProtectedPrefix As String = "shared:v1:"
    Private Const SharedProtectionPurpose As String = "Mercury Survey Programming shared repository token configuration"

    Public Property DimensionsUrl As String
    Public Property DimensionsUrls As New List(Of String)()
    Public Property RepositoryMappings As New Dictionary(Of String, RepositoryTemplateMapping)(StringComparer.OrdinalIgnoreCase)
    Public Property SaveLocation As String
    Public Property AuthMode As String = "form"
    Public Property UserField As String = "username"
    Public Property PasswordField As String = "password"
    Public Property SuccessContains As String
    Public Property FailureContains As String
    Public Property SaveLoginCredentials As Boolean
    Public Property SavedUsername As String
    Public Property SavedPasswordEncrypted As String
    Public Property SavedCredentialsByUrl As New Dictionary(Of String, SavedLoginCredential)(StringComparer.OrdinalIgnoreCase)
    Public Property SharedConfigurationGithubTokenEncrypted As String
    Public Property SuperUsers As New List(Of String)()

    Private Shared ReadOnly SettingsDirectory As String = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Mercury Survey Programming")

    Private Shared ReadOnly SettingsPath As String = Path.Combine(SettingsDirectory, "settings.json")
    Private Shared ReadOnly RepositoryMappingsPath As String = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "repositories.json")
    Private Shared ReadOnly SharedConfigurationTokenPath As String = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, SharedConfigurationTokenFileName)
    Private Shared ReadOnly LegacyRepositoryMappingsPath As String = Path.Combine(SettingsDirectory, "repositories.json")
    Private Shared ReadOnly LegacySettingsPath As String = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "DownloadRepoShell",
        "settings.json")

    Public Shared Function GetSettingsPath() As String
        Return SettingsPath
    End Function

    Public Shared Function GetRepositoryMappingsPath() As String
        Return RepositoryMappingsPath
    End Function

    Public Shared Function GetBootstrapTokenPath() As String
        Return SharedConfigurationTokenPath
    End Function

    Public Shared Function Load() As AppSettings
        Dim pathToLoad = SettingsPath
        If Not File.Exists(pathToLoad) AndAlso File.Exists(LegacySettingsPath) Then
            pathToLoad = LegacySettingsPath
        End If

        If Not File.Exists(pathToLoad) Then
            Dim empty = New AppSettings()
            empty.RepositoryMappings = LoadRepositoryMappings()
            empty.ApplyDefaults()
            Return empty
        End If

        Try
            Dim values = ReadSettingsFile(pathToLoad)
            Dim loaded = New AppSettings With {
                .DimensionsUrl = GetValue(values, NameOf(DimensionsUrl)),
                .DimensionsUrls = ParseList(GetValue(values, NameOf(DimensionsUrls))),
                .SaveLocation = GetValue(values, NameOf(SaveLocation)),
                .AuthMode = GetValue(values, NameOf(AuthMode)),
                .UserField = GetValue(values, NameOf(UserField)),
                .PasswordField = GetValue(values, NameOf(PasswordField)),
                .SuccessContains = GetValue(values, NameOf(SuccessContains)),
                .FailureContains = GetValue(values, NameOf(FailureContains)),
                .SaveLoginCredentials = GetBooleanValue(values, NameOf(SaveLoginCredentials)),
                .SavedUsername = GetValue(values, NameOf(SavedUsername)),
                .SavedPasswordEncrypted = GetValue(values, NameOf(SavedPasswordEncrypted)),
                .SavedCredentialsByUrl = ParseSavedCredentials(GetValue(values, NameOf(SavedCredentialsByUrl))),
                .SharedConfigurationGithubTokenEncrypted = GetValue(values, NameOf(SharedConfigurationGithubTokenEncrypted)),
                .SuperUsers = ParseList(GetValue(values, NameOf(SuperUsers)))
            }
            loaded.RepositoryMappings = LoadRepositoryMappings()
            loaded.ApplyDefaults()
            Return loaded
        Catch
            Dim empty = New AppSettings()
            empty.RepositoryMappings = LoadRepositoryMappings()
            empty.ApplyDefaults()
            Return empty
        End Try
    End Function

    Public Sub Save()
        Directory.CreateDirectory(SettingsDirectory)
        Dim lines = New List(Of String) From {
            CreateLine(NameOf(DimensionsUrl), DimensionsUrl),
            CreateLine(NameOf(DimensionsUrls), String.Join(Environment.NewLine, NormalizeUrls(DimensionsUrls).ToArray())),
            CreateLine(NameOf(SaveLocation), SaveLocation),
            CreateLine(NameOf(AuthMode), AuthMode),
            CreateLine(NameOf(UserField), UserField),
            CreateLine(NameOf(PasswordField), PasswordField),
            CreateLine(NameOf(SuccessContains), SuccessContains),
            CreateLine(NameOf(FailureContains), FailureContains),
            CreateLine(NameOf(SaveLoginCredentials), SaveLoginCredentials.ToString()),
            CreateLine(NameOf(SavedUsername), SavedUsername),
            CreateLine(NameOf(SavedPasswordEncrypted), SavedPasswordEncrypted),
            CreateLine(NameOf(SavedCredentialsByUrl), SerializeSavedCredentials()),
            CreateLine(NameOf(SharedConfigurationGithubTokenEncrypted), SharedConfigurationGithubTokenEncrypted),
            CreateLine(NameOf(SuperUsers), String.Join(Environment.NewLine, NormalizeSuperUsers(SuperUsers).ToArray()))
        }

        File.WriteAllLines(SettingsPath, lines.ToArray())
        SaveRepositoryMappings()
    End Sub

    Public Function IsOptionsIncomplete() As Boolean
        Return String.IsNullOrWhiteSpace(DimensionsUrl) OrElse NormalizeUrls(DimensionsUrls).Count = 0 OrElse Not IsSaveLocationRootValid(SaveLocation)
    End Function

    Public Shared Function GetRequiredSaveRootName() As String
        Return RequiredSaveRootFolderName
    End Function

    Public Shared Function IsSaveLocationRootValid(saveLocation As String) As Boolean
        If String.IsNullOrWhiteSpace(saveLocation) Then
            Return False
        End If

        Dim cleanedPath = Path.GetFullPath(saveLocation.Trim()).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
        Return String.Equals(Path.GetFileName(cleanedPath), RequiredSaveRootFolderName, StringComparison.OrdinalIgnoreCase)
    End Function

    Public Function GetProjectSaveLocation() As String
        If Not IsSaveLocationRootValid(SaveLocation) Then
            Throw New AppUserMessageException("Select the output folder named " & RequiredSaveRootFolderName & ".")
        End If

        Dim dimensionsFolder = GetDimensionsFolderName(DimensionsUrl)
        Return Path.Combine(Path.GetFullPath(SaveLocation.Trim()), dimensionsFolder, DateTime.Now.Year.ToString())
    End Function

    Public Shared Function GetDimensionsFolderName(dimensionsUrl As String) As String
        If String.IsNullOrWhiteSpace(dimensionsUrl) Then
            Throw New AppUserMessageException("Dimensions URL is required before the project save folder can be selected.")
        End If

        Dim host = dimensionsUrl.Trim()
        Dim uri As Uri = Nothing
        If Uri.TryCreate(host, UriKind.Absolute, uri) Then
            host = uri.Host
        End If

        Dim match = Regex.Match(host, "dimensions\d+", RegexOptions.IgnoreCase)
        If Not match.Success Then
            Throw New AppUserMessageException("Could not determine the Dimensions folder from URL: " & dimensionsUrl)
        End If

        Return match.Value.ToLowerInvariant()
    End Function

    Public Sub ApplyDefaults()
        If String.IsNullOrWhiteSpace(AuthMode) Then
            AuthMode = "form"
        End If

        If String.IsNullOrWhiteSpace(UserField) Then
            UserField = "username"
        End If

        If String.IsNullOrWhiteSpace(PasswordField) Then
            PasswordField = "password"
        End If

        DimensionsUrl = NormalizeDimensionsLoginUrl(DimensionsUrl)
        DimensionsUrls = NormalizeUrls(DimensionsUrls)
        SavedCredentialsByUrl = NormalizeSavedCredentials(SavedCredentialsByUrl)
        NormalizeRepositoryMappingStorageKeys()
        SuperUsers = NormalizeSuperUsers(SuperUsers)

        If Not SuperUsers.Contains(DefaultSuperUser) Then
            SuperUsers.Insert(0, DefaultSuperUser)
        End If

        If Not String.IsNullOrWhiteSpace(DimensionsUrl) AndAlso Not DimensionsUrls.Contains(DimensionsUrl) Then
            DimensionsUrls.Insert(0, DimensionsUrl)
        End If

        If RepositoryMappings IsNot Nothing Then
            For Each mappingKey As String In RepositoryMappings.Keys.OrderBy(Function(key) key, StringComparer.OrdinalIgnoreCase).ToList()
                Dim dimensionsUrl = CreateDimensionsUrlFromMappingKey(mappingKey)
                If Not String.IsNullOrWhiteSpace(dimensionsUrl) AndAlso Not DimensionsUrls.Contains(dimensionsUrl) Then
                    DimensionsUrls.Add(dimensionsUrl)
                End If
            Next
        End If

        If String.IsNullOrWhiteSpace(DimensionsUrl) AndAlso DimensionsUrls.Count > 0 Then
            DimensionsUrl = DimensionsUrls(0)
        End If

        If SaveLoginCredentials AndAlso Not String.IsNullOrWhiteSpace(DimensionsUrl) AndAlso
            Not String.IsNullOrWhiteSpace(SavedUsername) AndAlso Not String.IsNullOrWhiteSpace(SavedPasswordEncrypted) AndAlso
            Not SavedCredentialsByUrl.ContainsKey(NormalizeRepositoryMappingKey(DimensionsUrl)) Then
            SavedCredentialsByUrl(NormalizeRepositoryMappingKey(DimensionsUrl)) = New SavedLoginCredential With {
                .Username = SavedUsername,
                .PasswordEncrypted = SavedPasswordEncrypted
            }
        End If

        If RepositoryMappings Is Nothing Then
            RepositoryMappings = New Dictionary(Of String, RepositoryTemplateMapping)(StringComparer.OrdinalIgnoreCase)
        End If

        If Not RepositoryMappings.ContainsKey(DefaultDimensionsRepositoryHost) Then
            Dim defaultMapping = New RepositoryTemplateMapping()
            defaultMapping.SetTemplateInfo("classic", DefaultClassicRepositoryUrl, DefaultClassicOldMddName, DefaultRepositoryBranch)
            defaultMapping.SetTemplateInfo("modern", DefaultModernRepositoryUrl, DefaultModernOldMddName, DefaultRepositoryBranch)
            RepositoryMappings(DefaultDimensionsRepositoryHost) = defaultMapping
        Else
            If String.IsNullOrWhiteSpace(RepositoryMappings(DefaultDimensionsRepositoryHost).ClassicRepositoryUrl) Then
                RepositoryMappings(DefaultDimensionsRepositoryHost).ClassicRepositoryUrl = DefaultClassicRepositoryUrl
            End If

            If String.IsNullOrWhiteSpace(RepositoryMappings(DefaultDimensionsRepositoryHost).ModernRepositoryUrl) Then
                RepositoryMappings(DefaultDimensionsRepositoryHost).ModernRepositoryUrl = DefaultModernRepositoryUrl
            End If

            If String.IsNullOrWhiteSpace(RepositoryMappings(DefaultDimensionsRepositoryHost).GetOldMddName("classic")) Then
                RepositoryMappings(DefaultDimensionsRepositoryHost).SetTemplateInfo("classic", RepositoryMappings(DefaultDimensionsRepositoryHost).ClassicRepositoryUrl, DefaultClassicOldMddName, RepositoryMappings(DefaultDimensionsRepositoryHost).GetBranch("classic"))
            End If

            If String.IsNullOrWhiteSpace(RepositoryMappings(DefaultDimensionsRepositoryHost).GetOldMddName("modern")) Then
                RepositoryMappings(DefaultDimensionsRepositoryHost).SetTemplateInfo("modern", RepositoryMappings(DefaultDimensionsRepositoryHost).ModernRepositoryUrl, DefaultModernOldMddName, RepositoryMappings(DefaultDimensionsRepositoryHost).GetBranch("modern"))
            End If
        End If
    End Sub

    Public Function GetRepositoryUrlForDimensionsUrl(dimensionsUrl As String, templateKey As String) As String
        Dim mapping = GetRepositoryMappingForDimensionsUrl(dimensionsUrl)
        If mapping Is Nothing Then
            Return Nothing
        End If

        Return mapping.GetRepositoryUrl(templateKey)
    End Function

    Public Function GetOldMddNameForDimensionsUrl(dimensionsUrl As String, templateKey As String) As String
        Dim mapping = GetRepositoryMappingForDimensionsUrl(dimensionsUrl)
        If mapping Is Nothing Then
            Return Nothing
        End If

        Return mapping.GetOldMddName(templateKey)
    End Function

    Public Function GetBranchForDimensionsUrl(dimensionsUrl As String, templateKey As String) As String
        Dim mapping = GetRepositoryMappingForDimensionsUrl(dimensionsUrl)
        If mapping Is Nothing Then
            Return Nothing
        End If

        Return mapping.GetBranch(templateKey)
    End Function

    Public Function GetGithubTokenForDimensionsUrl(dimensionsUrl As String, templateKey As String) As String
        Dim mapping = GetRepositoryMappingForDimensionsUrl(dimensionsUrl)
        If mapping Is Nothing Then
            Return Nothing
        End If

        Dim savedToken = mapping.GetGithubToken(templateKey)
        If Not String.IsNullOrWhiteSpace(savedToken) Then
            Return savedToken
        End If

        Return GetGithubAppInstallationToken()
    End Function

    Public Function GetTemplateInfoForDimensionsUrl(dimensionsUrl As String, templateKey As String) As RepositoryTemplateInfo
        Dim mapping = GetRepositoryMappingForDimensionsUrl(dimensionsUrl)
        If mapping Is Nothing Then
            Return Nothing
        End If

        Dim templateInfo = mapping.GetTemplateInfo(templateKey)
        If templateInfo Is Nothing Then
            Return Nothing
        End If

        Return New RepositoryTemplateInfo With {
            .RepositoryUrl = templateInfo.RepositoryUrl,
            .OldMddName = templateInfo.OldMddName,
            .Branch = templateInfo.Branch,
            .GithubToken = templateInfo.GithubToken
        }
    End Function

    Public Sub SetGithubTokenForDimensionsUrl(dimensionsUrl As String, templateKey As String, githubToken As String)
        Dim mapping = GetRepositoryMappingForDimensionsUrl(dimensionsUrl)
        If mapping Is Nothing Then
            Throw New AppUserMessageException("No repository mapping exists for this Dimensions URL.")
        End If

        Dim templateInfo = mapping.GetTemplateInfo(templateKey)
        If templateInfo Is Nothing Then
            Throw New AppUserMessageException("No template mapping exists for this selection.")
        End If

        mapping.SetTemplateInfo(templateKey, templateInfo.RepositoryUrl, templateInfo.OldMddName, templateInfo.Branch, githubToken)
    End Sub

    Public Sub SetTemplateForDimensionsUrl(dimensionsUrl As String, templateKey As String, repositoryUrl As String, oldMddName As String, branch As String, githubToken As String, keepExistingTokenWhenBlank As Boolean)
        Dim normalizedUrl = NormalizeDimensionsLoginUrl(dimensionsUrl)
        Dim cleanedTemplateKey = NormalizeTemplateKey(templateKey)
        Dim cleanedRepositoryUrl = If(repositoryUrl, String.Empty).Trim()
        Dim cleanedGithubToken = If(githubToken, String.Empty).Trim()

        If String.IsNullOrWhiteSpace(normalizedUrl) Then
            Throw New AppUserMessageException("Select a Dimensions URL.")
        End If

        If String.IsNullOrWhiteSpace(cleanedTemplateKey) Then
            Throw New AppUserMessageException("Enter a template name.")
        End If

        If String.IsNullOrWhiteSpace(cleanedRepositoryUrl) Then
            Throw New AppUserMessageException("Enter the GitHub repository URL.")
        End If

        ApplyDefaults()
        AddDimensionsUrl(normalizedUrl)

        Dim mappingKey = GetRepositoryMappingStorageKey(normalizedUrl)
        If RepositoryMappings Is Nothing Then
            RepositoryMappings = New Dictionary(Of String, RepositoryTemplateMapping)(StringComparer.OrdinalIgnoreCase)
        End If

        Dim mapping = GetRepositoryMappingForDimensionsUrl(normalizedUrl)
        If mapping Is Nothing Then
            If Not RepositoryMappings.ContainsKey(mappingKey) Then
                RepositoryMappings(mappingKey) = New RepositoryTemplateMapping()
            End If

            mapping = RepositoryMappings(mappingKey)
        End If

        If keepExistingTokenWhenBlank AndAlso String.IsNullOrWhiteSpace(cleanedGithubToken) Then
            cleanedGithubToken = mapping.GetGithubToken(cleanedTemplateKey)
        End If

        mapping.SetTemplateInfo(cleanedTemplateKey, cleanedRepositoryUrl, If(oldMddName, String.Empty), If(branch, String.Empty), cleanedGithubToken)
    End Sub

    Public Sub RemoveTemplateForDimensionsUrl(dimensionsUrl As String, templateKey As String)
        Dim mapping = GetRepositoryMappingForDimensionsUrl(dimensionsUrl)
        If mapping Is Nothing Then
            Throw New AppUserMessageException("No repository mapping exists for this Dimensions URL.")
        End If

        Dim cleanedTemplateKey = NormalizeTemplateKey(templateKey)
        If String.IsNullOrWhiteSpace(cleanedTemplateKey) Then
            Throw New AppUserMessageException("Select a template to delete.")
        End If

        mapping.RemoveTemplate(cleanedTemplateKey)
        If mapping.GetTemplateKeys().Count = 0 Then
            Dim mappingKey = GetRepositoryMappingKeyForDimensionsUrl(dimensionsUrl)
            If RepositoryMappings IsNot Nothing AndAlso RepositoryMappings.ContainsKey(mappingKey) Then
                RepositoryMappings.Remove(mappingKey)
            End If
        End If
    End Sub

    Public Sub SetSharedConfigurationGithubToken(githubToken As String)
        SharedConfigurationGithubTokenEncrypted = ProtectValue(If(githubToken, String.Empty).Trim())
    End Sub

    Public Function GetSharedConfigurationGithubToken() As String
        Return UnprotectValue(SharedConfigurationGithubTokenEncrypted)
    End Function

    Public Function IsSuperUser(username As String) As Boolean
        Dim cleanedUsername = NormalizeSuperUserName(username)
        If String.IsNullOrWhiteSpace(cleanedUsername) Then
            Return False
        End If

        ApplyDefaults()
        Return SuperUsers.Contains(cleanedUsername)
    End Function

    Public Sub AddSuperUser(username As String)
        Dim cleanedUsername = NormalizeSuperUserName(username)
        If String.IsNullOrWhiteSpace(cleanedUsername) Then
            Throw New ArgumentException("Enter a superuser login name.")
        End If

        ApplyDefaults()
        If Not SuperUsers.Contains(cleanedUsername) Then
            SuperUsers.Add(cleanedUsername)
        End If
    End Sub

    Public Sub RemoveSuperUser(username As String)
        Dim cleanedUsername = NormalizeSuperUserName(username)
        If String.Equals(cleanedUsername, DefaultSuperUser, StringComparison.OrdinalIgnoreCase) Then
            Throw New AppUserMessageException(DefaultSuperUser & " is the default superuser and cannot be removed.")
        End If

        ApplyDefaults()
        SuperUsers.Remove(cleanedUsername)
    End Sub

    Public Async Function SyncSuperUsersFromGithubAsync() As Task(Of Boolean)
        Dim json = Await DownloadSharedTextFileWithFallbackAsync(SuperUsersRepositoryPath)
        If String.IsNullOrWhiteSpace(json) Then
            Return False
        End If

        Dim downloadedUsers = ParseJsonStringArray(json)
        If downloadedUsers.Count = 0 Then
            Return False
        End If

        SuperUsers = NormalizeSuperUsers(downloadedUsers)
        ApplyDefaults()
        Save()
        Return True
    End Function

    Public Async Function SyncRepositoryMappingsFromGithubAsync() As Task(Of Boolean)
        Dim json = Await DownloadSharedTextFileWithFallbackAsync(RepositoryMappingsRepositoryPath)
        If String.IsNullOrWhiteSpace(json) Then
            Return False
        End If

        Dim downloadedMappings = ParseRepositoryMappingsJson(json)
        If downloadedMappings.Count = 0 Then
            Return False
        End If

        PreserveLocalGithubTokens(downloadedMappings)
        RepositoryMappings = downloadedMappings
        ApplyDefaults()
        SaveRepositoryMappings()

        Return True
    End Function

    Public Async Function UploadRepositoryMappingsToGithubAsync(templateKey As String) As Task
        ApplyDefaults()
        SaveRepositoryMappings()

        Await UploadSharedTextFileWithFallbackAsync(
            templateKey,
            RepositoryMappingsRepositoryPath,
            SerializeRepositoryMappingsJson(),
            "Update shared repository configuration",
            "GitHub could not upload repositories.json.")
    End Function

    Public Function GetRepositoryMappingsSyncText() As String
        ApplyDefaults()
        Return SerializeRepositoryMappingsJson()
    End Function

    Private Sub NormalizeRepositoryMappingStorageKeys()
        If RepositoryMappings Is Nothing Then
            RepositoryMappings = New Dictionary(Of String, RepositoryTemplateMapping)(StringComparer.OrdinalIgnoreCase)
            Return
        End If

        Dim normalizedMappings = New Dictionary(Of String, RepositoryTemplateMapping)(StringComparer.OrdinalIgnoreCase)
        For Each mappingEntry In RepositoryMappings.ToList()
            Dim storageKey = GetRepositoryMappingStorageKey(mappingEntry.Key)
            If String.IsNullOrWhiteSpace(storageKey) Then
                Continue For
            End If

            If Not normalizedMappings.ContainsKey(storageKey) Then
                normalizedMappings(storageKey) = New RepositoryTemplateMapping()
            End If

            Dim targetMapping = normalizedMappings(storageKey)
            If mappingEntry.Value Is Nothing Then
                Continue For
            End If

            For Each templateKey As String In mappingEntry.Value.GetTemplateKeys()
                If targetMapping.GetTemplateInfo(templateKey) IsNot Nothing Then
                    Continue For
                End If

                Dim templateInfo = mappingEntry.Value.GetTemplateInfo(templateKey)
                If templateInfo IsNot Nothing Then
                    targetMapping.SetTemplateInfo(templateKey, templateInfo.RepositoryUrl, templateInfo.OldMddName, templateInfo.Branch, templateInfo.GithubToken)
                End If
            Next
        Next

        RepositoryMappings = normalizedMappings
    End Sub

    Private Sub PreserveLocalGithubTokens(downloadedMappings As Dictionary(Of String, RepositoryTemplateMapping))
        If downloadedMappings Is Nothing OrElse RepositoryMappings Is Nothing Then
            Return
        End If

        For Each downloadedEntry In downloadedMappings
            If downloadedEntry.Value Is Nothing Then
                Continue For
            End If

            Dim localMapping As RepositoryTemplateMapping = Nothing
            Dim localMappingKey = GetRepositoryMappingKeyForDimensionsUrl(downloadedEntry.Key)
            If Not String.IsNullOrWhiteSpace(localMappingKey) AndAlso RepositoryMappings.ContainsKey(localMappingKey) Then
                localMapping = RepositoryMappings(localMappingKey)
            ElseIf RepositoryMappings.ContainsKey(downloadedEntry.Key) Then
                localMapping = RepositoryMappings(downloadedEntry.Key)
            End If

            If localMapping Is Nothing Then
                Continue For
            End If

            For Each templateKey As String In downloadedEntry.Value.GetTemplateKeys()
                Dim downloadedInfo = downloadedEntry.Value.GetTemplateInfo(templateKey)
                Dim localInfo = localMapping.GetTemplateInfo(templateKey)

                If downloadedInfo Is Nothing OrElse localInfo Is Nothing Then
                    Continue For
                End If

                If String.IsNullOrWhiteSpace(downloadedInfo.GithubToken) AndAlso Not String.IsNullOrWhiteSpace(localInfo.GithubToken) Then
                    downloadedEntry.Value.SetTemplateInfo(templateKey, downloadedInfo.RepositoryUrl, downloadedInfo.OldMddName, downloadedInfo.Branch, localInfo.GithubToken)
                    AppLogger.Info("Preserved locally saved GitHub token for template during shared configuration sync: " & templateKey)
                End If
            Next
        Next
    End Sub

    Public Async Function UploadSuperUsersToGithubAsync(templateKey As String) As Task
        ApplyDefaults()
        Await UploadSharedTextFileWithFallbackAsync(
            templateKey,
            SuperUsersRepositoryPath,
            SerializeJsonStringArray(SuperUsers),
            "Update superuser list",
            "GitHub could not upload superusers.json.")
    End Function

    Public Async Function RecordUserLoginAsync(username As String, appVersion As String) As Task
        Dim cleanedUsername = NormalizeSuperUserName(username)
        If String.IsNullOrWhiteSpace(cleanedUsername) Then
            Return
        End If

        Dim records As List(Of UserLoginRecord)
        Try
            records = Await GetUserLoginRecordsFromGithubAsync()
        Catch ex As Exception
            AppLogger.Error("Could not download user login log before recording login.", ex)
            records = New List(Of UserLoginRecord)()
        End Try

        Dim existingRecord = records.FirstOrDefault(Function(record) String.Equals(record.Username, cleanedUsername, StringComparison.OrdinalIgnoreCase))
        If existingRecord Is Nothing Then
            existingRecord = New UserLoginRecord With {.Username = cleanedUsername}
            records.Add(existingRecord)
        End If

        existingRecord.LastLoginUtc = DateTime.UtcNow
        existingRecord.LastLoginLocal = DateTime.Now
        existingRecord.Version = If(appVersion, String.Empty).Trim()
        existingRecord.Machine = Environment.MachineName
        existingRecord.DimensionsUrl = If(DimensionsUrl, String.Empty).Trim()

        Await UploadSharedTextFileWithFallbackAsync(
            String.Empty,
            UserLoginLogRepositoryPath,
            SerializeUserLoginRecordsJson(records),
            "Update user login activity",
            "GitHub could not upload user-logins.json.")
    End Function

    Public Async Function GetUserLoginRecordsFromGithubAsync() As Task(Of List(Of UserLoginRecord))
        Try
            Dim json = Await DownloadSharedTextFileWithFallbackAsync(UserLoginLogRepositoryPath)
            Return ParseUserLoginRecordsJson(json)
        Catch ex As Exception When IsGithubNotFoundFailure(ex)
            Return New List(Of UserLoginRecord)()
        End Try
    End Function

    Public Async Function EnsureNoTemplateUploadInProgressAsync() As Task
        Dim json = Await DownloadSharedTextFileWithFallbackAsync(UploadLockRepositoryPath)
        If String.IsNullOrWhiteSpace(json) Then
            Return
        End If

        Dim properties = ParseJsonObjectProperties(json)
        Dim createdUtc = ParseUtcDate(GetJsonPropertyString(properties, "createdUtc"))
        Dim notBeforeUtc = ParseUtcDate(GetJsonPropertyString(properties, "notBeforeUtc"))

        If createdUtc.HasValue AndAlso DateTime.UtcNow.Subtract(createdUtc.Value).TotalMinutes > UploadLockStaleMinutes Then
            AppLogger.Info("Template upload lock is stale. Attempting to clear it before download.")
            Await ClearTemplateUploadLockAsync(GetJsonPropertyString(properties, "templateKey"))
            Return
        End If

        Dim uploader = GetJsonPropertyString(properties, "username")
        Dim templateName = GetJsonPropertyString(properties, "templateName")
        Dim machineName = GetJsonPropertyString(properties, "machine")
        Dim message = "A template upload is currently in progress." & Environment.NewLine & Environment.NewLine &
            "Downloads are temporarily locked so you do not copy a partial template update." & Environment.NewLine &
            "Please try download after " & UploadLockRetryMinutes.ToString() & " minutes."

        If notBeforeUtc.HasValue Then
            message &= Environment.NewLine & "Do not download before: " & notBeforeUtc.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss")
        End If

        If Not String.IsNullOrWhiteSpace(templateName) Then
            message &= Environment.NewLine & "Template: " & templateName
        End If

        If Not String.IsNullOrWhiteSpace(uploader) Then
            message &= Environment.NewLine & "Upload started by: " & uploader
        End If

        If Not String.IsNullOrWhiteSpace(machineName) Then
            message &= Environment.NewLine & "Machine: " & machineName
        End If

        Throw New AppUserMessageException(message)
    End Function

    Public Async Function CreateTemplateUploadLockAsync(templateKey As String, templateName As String, repositoryUrl As String, username As String) As Task
        Dim createdUtc = DateTime.UtcNow
        Dim lines = New List(Of String) From {
            "{",
            "  ""createdUtc"": """ & EscapeJsonString(createdUtc.ToString("o")) & """,",
            "  ""notBeforeUtc"": """ & EscapeJsonString(createdUtc.AddMinutes(UploadLockRetryMinutes).ToString("o")) & """,",
            "  ""username"": """ & EscapeJsonString(username) & """,",
            "  ""templateKey"": """ & EscapeJsonString(templateKey) & """,",
            "  ""templateName"": """ & EscapeJsonString(templateName) & """,",
            "  ""repositoryUrl"": """ & EscapeJsonString(repositoryUrl) & """,",
            "  ""machine"": """ & EscapeJsonString(Environment.MachineName) & """",
            "}"
        }

        Await UploadSharedTextFileWithFallbackAsync(
            templateKey,
            UploadLockRepositoryPath,
            String.Join(Environment.NewLine, lines.ToArray()),
            "Create template upload lock",
            "GitHub could not create the shared upload lock.")

        AppLogger.Info("Created shared template upload lock.")
    End Function

    Public Async Function ClearTemplateUploadLockAsync(templateKey As String) As Task
        Try
            Await DeleteSharedTextFileWithFallbackAsync(templateKey, UploadLockRepositoryPath, "Remove template upload lock")
            AppLogger.Info("Removed shared template upload lock.")
        Catch ex As Exception
            AppLogger.Error("Could not remove shared template upload lock.", ex)
        End Try
    End Function

    Private Async Function DownloadSharedTextFileWithFallbackAsync(relativePath As String) As Task(Of String)
        Dim lastAuthException As Exception = Nothing

        For Each githubToken As String In GetSharedConfigurationReadTokenCandidates()
            Try
                Return Await GithubRepositoryUploader.DownloadTextFileAsync(SharedConfigurationRepositoryUrl, SharedConfigurationBranch, githubToken, relativePath)
            Catch ex As Exception When IsGithubAuthenticationFailure(ex)
                lastAuthException = ex
                AppLogger.Info("Shared configuration read credential failed for " & relativePath & ". Trying next credential.")
            End Try
        Next

        If lastAuthException IsNot Nothing Then
            Throw lastAuthException
        End If

        Return Nothing
    End Function

    Private Async Function UploadSharedTextFileWithFallbackAsync(templateKey As String, relativePath As String, text As String, commitMessage As String, failureMessage As String) As Task
        Dim lastAuthException As Exception = Nothing

        For Each githubToken As String In GetSharedConfigurationWriteTokenCandidates(templateKey)
            If String.IsNullOrWhiteSpace(githubToken) Then
                Continue For
            End If

            Try
                Await GithubRepositoryUploader.UploadTextFileAsync(
                    SharedConfigurationRepositoryUrl,
                    SharedConfigurationBranch,
                    githubToken,
                    relativePath,
                    text,
                    commitMessage)
                Return
            Catch ex As Exception When IsGithubAuthenticationFailure(ex)
                lastAuthException = ex
                AppLogger.Info("Shared configuration write credential failed for " & relativePath & ". Trying next credential.")
            End Try
        Next

        If lastAuthException IsNot Nothing Then
            Throw New AppUserMessageException(failureMessage & " The saved shared GitHub credential was rejected. Update the shared GitHub token or GitHub App configuration." & Environment.NewLine & Environment.NewLine & "Details: " & lastAuthException.Message, lastAuthException)
        End If

        Throw New AppUserMessageException(failureMessage & " No shared GitHub write credential is available.")
    End Function

    Private Async Function DeleteSharedTextFileWithFallbackAsync(templateKey As String, relativePath As String, commitMessage As String) As Task
        Dim lastAuthException As Exception = Nothing

        For Each githubToken As String In GetSharedConfigurationWriteTokenCandidates(templateKey)
            If String.IsNullOrWhiteSpace(githubToken) Then
                Continue For
            End If

            Try
                Await GithubRepositoryUploader.DeleteTextFileIfExistsAsync(
                    SharedConfigurationRepositoryUrl,
                    SharedConfigurationBranch,
                    githubToken,
                    relativePath,
                    commitMessage)
                Return
            Catch ex As Exception When IsGithubAuthenticationFailure(ex)
                lastAuthException = ex
                AppLogger.Info("Shared configuration delete credential failed for " & relativePath & ". Trying next credential.")
            End Try
        Next

        If lastAuthException IsNot Nothing Then
            Throw lastAuthException
        End If
    End Function

    Private Iterator Function GetSharedConfigurationReadTokenCandidates() As IEnumerable(Of String)
        Yield String.Empty

        For Each githubToken As String In GetSharedConfigurationWriteTokenCandidates(String.Empty)
            If Not String.IsNullOrWhiteSpace(githubToken) Then
                Yield githubToken
            End If
        Next
    End Function

    Private Iterator Function GetSharedConfigurationWriteTokenCandidates(templateKey As String) As IEnumerable(Of String)
        Dim yieldedTokens = New HashSet(Of String)(StringComparer.Ordinal)

        For Each githubToken As String In New String() {
            GetGithubAppInstallationToken(),
            LoadSharedConfigurationGithubToken(),
            GetSharedConfigurationGithubToken()
        }
            Dim cleanedToken = If(githubToken, String.Empty).Trim()
            If String.IsNullOrWhiteSpace(cleanedToken) OrElse yieldedTokens.Contains(cleanedToken) Then
                Continue For
            End If

            yieldedTokens.Add(cleanedToken)
            Yield cleanedToken
        Next
    End Function

    Private Shared Function IsGithubNotFoundFailure(ex As Exception) As Boolean
        Dim message = If(ex Is Nothing, String.Empty, ex.Message)
        Return message.IndexOf("HTTP 404", StringComparison.OrdinalIgnoreCase) >= 0 OrElse
            message.IndexOf("Not Found", StringComparison.OrdinalIgnoreCase) >= 0
    End Function

    Private Shared Function IsGithubAuthenticationFailure(ex As Exception) As Boolean
        Dim message = If(ex Is Nothing, String.Empty, ex.Message)
        Return message.IndexOf("HTTP 401", StringComparison.OrdinalIgnoreCase) >= 0 OrElse
            message.IndexOf("HTTP 403", StringComparison.OrdinalIgnoreCase) >= 0 OrElse
            message.IndexOf("Bad credentials", StringComparison.OrdinalIgnoreCase) >= 0
    End Function

    Private Function GetSharedConfigurationWriteToken(templateKey As String) As String
        Dim savedSharedToken = GetSharedConfigurationGithubToken()
        If Not String.IsNullOrWhiteSpace(savedSharedToken) Then
            Return savedSharedToken
        End If

        Dim bundledSharedToken = LoadSharedConfigurationGithubToken()
        If Not String.IsNullOrWhiteSpace(bundledSharedToken) Then
            Return bundledSharedToken
        End If

        Return GetGithubAppInstallationToken()
    End Function

    Private Function GetFirstRepositoryAccessForDimensionsUrl(dimensionsUrl As String) As RepositoryAccessInfo
        Dim mapping = GetRepositoryMappingForDimensionsUrl(dimensionsUrl)
        If mapping Is Nothing Then
            Return Nothing
        End If

        For Each templateKey As String In mapping.GetTemplateKeys()
            Dim accessInfo = GetRepositoryAccessForDimensionsUrl(dimensionsUrl, templateKey)
            If accessInfo IsNot Nothing AndAlso Not String.IsNullOrWhiteSpace(accessInfo.GithubToken) Then
                Return accessInfo
            End If
        Next

        Return Nothing
    End Function

    Private Function GetFirstRepositoryAccess() As RepositoryAccessInfo
        ApplyDefaults()

        For Each dimensionsUrl As String In DimensionsUrls
            Dim accessInfo = GetFirstRepositoryAccessForDimensionsUrl(dimensionsUrl)
            If accessInfo IsNot Nothing AndAlso Not String.IsNullOrWhiteSpace(accessInfo.GithubToken) Then
                Return accessInfo
            End If
        Next

        Return Nothing
    End Function

    Private Function GetSharedConfigurationToken() As String
        Dim bundledSharedToken = LoadSharedConfigurationGithubToken()
        If Not String.IsNullOrWhiteSpace(bundledSharedToken) Then
            Return bundledSharedToken
        End If

        Dim savedSharedToken = GetSharedConfigurationGithubToken()
        If Not String.IsNullOrWhiteSpace(savedSharedToken) Then
            Return savedSharedToken
        End If

        Return GetGithubAppInstallationToken()
    End Function

    Private Shared Function GetGithubAppInstallationToken() As String
        Try
            Return GithubAppAuthenticator.GetInstallationToken()
        Catch ex As Exception
            AppLogger.Error("Could not get GitHub App installation token.", ex)
            Return String.Empty
        End Try
    End Function

    Private Function GetFirstRepositoryAccessCandidate() As RepositoryAccessInfo
        ApplyDefaults()

        For Each dimensionsUrl As String In DimensionsUrls
            Dim mapping = GetRepositoryMappingForDimensionsUrl(dimensionsUrl)
            If mapping Is Nothing Then
                Continue For
            End If

            For Each templateKey As String In mapping.GetTemplateKeys()
                Dim accessInfo = GetRepositoryAccessForDimensionsUrl(dimensionsUrl, templateKey)
                If accessInfo IsNot Nothing AndAlso Not String.IsNullOrWhiteSpace(accessInfo.RepositoryUrl) Then
                    Return accessInfo
                End If
            Next
        Next

        Return Nothing
    End Function

    Private Function GetRepositoryAccessForDimensionsUrl(dimensionsUrl As String, templateKey As String) As RepositoryAccessInfo
        Dim mapping = GetRepositoryMappingForDimensionsUrl(dimensionsUrl)
        If mapping Is Nothing Then
            Return Nothing
        End If

        Dim templateInfo = mapping.GetTemplateInfo(templateKey)
        If templateInfo Is Nothing OrElse String.IsNullOrWhiteSpace(templateInfo.RepositoryUrl) Then
            Return Nothing
        End If

        Return New RepositoryAccessInfo With {
            .RepositoryUrl = templateInfo.RepositoryUrl,
            .Branch = If(String.IsNullOrWhiteSpace(templateInfo.Branch), DefaultRepositoryBranch, templateInfo.Branch),
            .GithubToken = templateInfo.GithubToken
        }
    End Function

    Public Function GetTemplateKeysForDimensionsUrl(dimensionsUrl As String) As List(Of String)
        Dim mapping = GetRepositoryMappingForDimensionsUrl(dimensionsUrl)
        If mapping Is Nothing Then
            Return New List(Of String)()
        End If

        Return mapping.GetTemplateKeys()
    End Function

    Private Function GetRepositoryMappingForDimensionsUrl(dimensionsUrl As String) As RepositoryTemplateMapping
        Dim mappingKey = GetRepositoryMappingKeyForDimensionsUrl(dimensionsUrl)
        If String.IsNullOrWhiteSpace(mappingKey) Then
            Return Nothing
        End If

        Return RepositoryMappings(mappingKey)
    End Function

    Private Function GetRepositoryMappingKeyForDimensionsUrl(dimensionsUrl As String) As String
        If RepositoryMappings Is Nothing OrElse String.IsNullOrWhiteSpace(dimensionsUrl) Then
            Return Nothing
        End If

        Dim normalizedUrl = NormalizeRepositoryMappingKey(dimensionsUrl)
        For Each mapping In RepositoryMappings
            Dim normalizedKey = NormalizeRepositoryMappingKey(mapping.Key)
            If String.IsNullOrWhiteSpace(normalizedKey) Then
                Continue For
            End If

            If normalizedUrl.Equals(normalizedKey, StringComparison.OrdinalIgnoreCase) OrElse
                normalizedUrl.StartsWith(normalizedKey & "/", StringComparison.OrdinalIgnoreCase) OrElse
                normalizedUrl.StartsWith(normalizedKey & ":", StringComparison.OrdinalIgnoreCase) Then
                Return mapping.Key
            End If
        Next

        Return Nothing
    End Function

    Public Function GetSavedPassword() As String
        Return GetSavedPasswordForUrl(DimensionsUrl)
    End Function

    Public Function GetSavedUsernameForUrl(url As String) As String
        Dim credential = GetSavedCredentialForUrl(url)
        If credential IsNot Nothing Then
            Return credential.Username
        End If

        Return If(SavedUsername, String.Empty)
    End Function

    Public Function GetSavedPasswordForUrl(url As String) As String
        Dim credential = GetSavedCredentialForUrl(url)
        Dim encryptedPassword = If(credential Is Nothing, SavedPasswordEncrypted, credential.PasswordEncrypted)

        If String.IsNullOrWhiteSpace(encryptedPassword) Then
            Return String.Empty
        End If

        Try
            Dim encryptedBytes = Convert.FromBase64String(encryptedPassword)
            Dim plainBytes = ProtectedData.Unprotect(encryptedBytes, Nothing, DataProtectionScope.CurrentUser)
            Return Encoding.UTF8.GetString(plainBytes)
        Catch
            Return String.Empty
        End Try
    End Function

    Public Sub SetSavedCredentials(username As String, password As String)
        SetSavedCredentialsForUrl(DimensionsUrl, username, password)
    End Sub

    Public Sub SetSavedCredentialsForUrl(url As String, username As String, password As String)
        Dim normalizedUrl = NormalizeDimensionsLoginUrl(url)
        If String.IsNullOrWhiteSpace(normalizedUrl) Then
            normalizedUrl = DimensionsUrl
        End If

        SaveLoginCredentials = True
        SavedUsername = If(username, String.Empty)

        Dim plainBytes = Encoding.UTF8.GetBytes(If(password, String.Empty))
        Dim encryptedBytes = ProtectedData.Protect(plainBytes, Nothing, DataProtectionScope.CurrentUser)
        SavedPasswordEncrypted = Convert.ToBase64String(encryptedBytes)

        If SavedCredentialsByUrl Is Nothing Then
            SavedCredentialsByUrl = New Dictionary(Of String, SavedLoginCredential)(StringComparer.OrdinalIgnoreCase)
        End If

        SavedCredentialsByUrl(NormalizeRepositoryMappingKey(normalizedUrl)) = New SavedLoginCredential With {
            .Username = SavedUsername,
            .PasswordEncrypted = SavedPasswordEncrypted
        }
    End Sub

    Public Sub ClearSavedCredentials()
        ClearSavedCredentialsForUrl(DimensionsUrl)
    End Sub

    Public Sub ClearSavedCredentialsForUrl(url As String)
        Dim normalizedKey = NormalizeRepositoryMappingKey(NormalizeDimensionsLoginUrl(url))
        If SavedCredentialsByUrl IsNot Nothing AndAlso Not String.IsNullOrWhiteSpace(normalizedKey) AndAlso SavedCredentialsByUrl.ContainsKey(normalizedKey) Then
            SavedCredentialsByUrl.Remove(normalizedKey)
        End If

        SaveLoginCredentials = SavedCredentialsByUrl IsNot Nothing AndAlso SavedCredentialsByUrl.Count > 0
        SavedUsername = String.Empty
        SavedPasswordEncrypted = String.Empty
    End Sub

    Private Function GetSavedCredentialForUrl(url As String) As SavedLoginCredential
        If SavedCredentialsByUrl Is Nothing Then
            Return Nothing
        End If

        Dim normalizedKey = NormalizeRepositoryMappingKey(NormalizeDimensionsLoginUrl(url))
        If Not String.IsNullOrWhiteSpace(normalizedKey) AndAlso SavedCredentialsByUrl.ContainsKey(normalizedKey) Then
            Return SavedCredentialsByUrl(normalizedKey)
        End If

        Return Nothing
    End Function

    Public Sub SelectDimensionsUrl(url As String)
        DimensionsUrl = NormalizeDimensionsLoginUrl(url)
        ApplyDefaults()
    End Sub

    Public Sub AddDimensionsUrl(url As String)
        Dim normalizedUrl = NormalizeDimensionsLoginUrl(url)
        If String.IsNullOrWhiteSpace(normalizedUrl) Then
            Return
        End If

        DimensionsUrls = NormalizeUrls(DimensionsUrls)
        If Not DimensionsUrls.Contains(normalizedUrl) Then
            DimensionsUrls.Add(normalizedUrl)
        End If

        DimensionsUrl = normalizedUrl
    End Sub

    Public Sub RemoveDimensionsUrl(url As String)
        Dim normalizedUrl = NormalizeDimensionsLoginUrl(url)
        If String.IsNullOrWhiteSpace(normalizedUrl) Then
            Return
        End If

        Dim normalizedKey = NormalizeRepositoryMappingKey(normalizedUrl)
        DimensionsUrls = NormalizeUrls(DimensionsUrls).
            Where(Function(existingUrl) Not String.Equals(NormalizeRepositoryMappingKey(existingUrl), normalizedKey, StringComparison.OrdinalIgnoreCase)).
            ToList()

        If RepositoryMappings IsNot Nothing Then
            For Each mappingKey As String In RepositoryMappings.Keys.ToList()
                If String.Equals(NormalizeRepositoryMappingKey(mappingKey), normalizedKey, StringComparison.OrdinalIgnoreCase) Then
                    RepositoryMappings.Remove(mappingKey)
                End If
            Next
        End If

        If SavedCredentialsByUrl IsNot Nothing AndAlso SavedCredentialsByUrl.ContainsKey(normalizedKey) Then
            SavedCredentialsByUrl.Remove(normalizedKey)
        End If

        If String.Equals(NormalizeRepositoryMappingKey(DimensionsUrl), normalizedKey, StringComparison.OrdinalIgnoreCase) Then
            DimensionsUrl = If(DimensionsUrls.Count > 0, DimensionsUrls(0), String.Empty)
        End If
    End Sub

    Private Shared Function ReadSettingsFile(path As String) As Dictionary(Of String, String)
        Dim values = New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)

        For Each line In File.ReadAllLines(path)
            Dim separatorIndex = line.IndexOf("="c)
            If separatorIndex <= 0 Then
                Continue For
            End If

            Dim key = line.Substring(0, separatorIndex)
            Dim encodedValue = line.Substring(separatorIndex + 1)
            values(key) = Encoding.UTF8.GetString(Convert.FromBase64String(encodedValue))
        Next

        Return values
    End Function

    Private Shared Function GetValue(values As Dictionary(Of String, String), key As String) As String
        If values.ContainsKey(key) Then
            Return values(key)
        End If

        Return Nothing
    End Function

    Private Shared Function GetBooleanValue(values As Dictionary(Of String, String), key As String) As Boolean
        Dim rawValue = GetValue(values, key)
        Dim parsedValue As Boolean
        If Boolean.TryParse(rawValue, parsedValue) Then
            Return parsedValue
        End If

        Return False
    End Function

    Private Shared Function CreateLine(key As String, value As String) As String
        Dim encodedValue = Convert.ToBase64String(Encoding.UTF8.GetBytes(If(value, String.Empty)))
        Return key & "=" & encodedValue
    End Function

    Private Function SerializeSavedCredentials() As String
        Dim lines = New List(Of String)()
        Dim normalizedCredentials = NormalizeSavedCredentials(SavedCredentialsByUrl)

        For Each key As String In normalizedCredentials.Keys.OrderBy(Function(value) value, StringComparer.OrdinalIgnoreCase)
            Dim credential = normalizedCredentials(key)
            lines.Add(Uri.EscapeDataString(key) & Convert.ToChar(9) &
                Convert.ToBase64String(Encoding.UTF8.GetBytes(If(credential.Username, String.Empty))) & Convert.ToChar(9) &
                If(credential.PasswordEncrypted, String.Empty))
        Next

        Return String.Join(Environment.NewLine, lines.ToArray())
    End Function

    Private Shared Function ParseSavedCredentials(value As String) As Dictionary(Of String, SavedLoginCredential)
        Dim credentials = New Dictionary(Of String, SavedLoginCredential)(StringComparer.OrdinalIgnoreCase)
        If String.IsNullOrWhiteSpace(value) Then
            Return credentials
        End If

        For Each line As String In value.Split(New String() {Environment.NewLine}, StringSplitOptions.RemoveEmptyEntries)
            Dim parts = line.Split(Convert.ToChar(9))
            If parts.Length < 3 Then
                Continue For
            End If

            Dim key = NormalizeRepositoryMappingKey(Uri.UnescapeDataString(parts(0)))
            If String.IsNullOrWhiteSpace(key) Then
                Continue For
            End If

            Dim username = String.Empty
            Try
                username = Encoding.UTF8.GetString(Convert.FromBase64String(parts(1)))
            Catch
                username = String.Empty
            End Try

            credentials(key) = New SavedLoginCredential With {
                .Username = username,
                .PasswordEncrypted = parts(2)
            }
        Next

        Return credentials
    End Function

    Private Shared Function LoadRepositoryMappings() As Dictionary(Of String, RepositoryTemplateMapping)
        Dim mappings = New Dictionary(Of String, RepositoryTemplateMapping)(StringComparer.OrdinalIgnoreCase)

        If Not File.Exists(RepositoryMappingsPath) AndAlso File.Exists(LegacyRepositoryMappingsPath) Then
            Try
                Directory.CreateDirectory(Path.GetDirectoryName(RepositoryMappingsPath))
                File.Copy(LegacyRepositoryMappingsPath, RepositoryMappingsPath, overwrite:=False)
            Catch
            End Try
        End If

        Try
            Dim json = LoadRepositoryMappingsJson()
            mappings = ParseRepositoryMappingsJson(json)
        Catch
        End Try

        If mappings.Count = 0 Then
            Dim defaultMapping = New RepositoryTemplateMapping()
            defaultMapping.SetTemplateInfo("classic", DefaultClassicRepositoryUrl, DefaultClassicOldMddName, DefaultRepositoryBranch)
            defaultMapping.SetTemplateInfo("modern", DefaultModernRepositoryUrl, DefaultModernOldMddName, DefaultRepositoryBranch)
            mappings(DefaultDimensionsRepositoryHost) = defaultMapping
        End If

        Return mappings
    End Function

    Private Shared Function ParseRepositoryMappingsJson(json As String) As Dictionary(Of String, RepositoryTemplateMapping)
        Dim mappings = New Dictionary(Of String, RepositoryTemplateMapping)(StringComparer.OrdinalIgnoreCase)
        Dim rootProperties = ParseJsonObjectProperties(json)

        For Each rootProperty In rootProperties
            Dim key = rootProperty.Key.Trim()
            Dim value = rootProperty.Value.Trim()

            If String.IsNullOrWhiteSpace(key) OrElse String.IsNullOrWhiteSpace(value) Then
                Continue For
            End If

            If value.StartsWith("""", StringComparison.Ordinal) Then
                mappings(key) = New RepositoryTemplateMapping With {
                    .ClassicRepositoryUrl = UnquoteJsonString(value),
                    .ModernRepositoryUrl = String.Empty
                }
                Continue For
            End If

            If Not value.StartsWith("{", StringComparison.Ordinal) Then
                Continue For
            End If

            Dim repositoryMapping = New RepositoryTemplateMapping()
            Dim templateProperties = ParseJsonObjectProperties(value)

            For Each templateProperty In templateProperties
                Dim templateKey = templateProperty.Key.Trim()
                Dim templateValue = templateProperty.Value.Trim()

                If templateValue.StartsWith("""", StringComparison.Ordinal) Then
                    repositoryMapping.SetRepositoryUrl(templateKey, UnquoteJsonString(templateValue))
                ElseIf templateValue.StartsWith("{", StringComparison.Ordinal) Then
                    Dim templateDetails = ParseJsonObjectProperties(templateValue)
                    Dim repositoryUrl = GetJsonPropertyString(templateDetails, "repositoryUrl")
                    If String.IsNullOrWhiteSpace(repositoryUrl) Then
                        repositoryUrl = GetJsonPropertyString(templateDetails, "repoUrl")
                    End If
                    If String.IsNullOrWhiteSpace(repositoryUrl) Then
                        repositoryUrl = GetJsonPropertyString(templateDetails, "url")
                    End If

                    Dim oldMddName = GetJsonPropertyString(templateDetails, "oldMddName")
                    If String.IsNullOrWhiteSpace(oldMddName) Then
                        oldMddName = GetJsonPropertyString(templateDetails, "oldProjectName")
                    End If

                    Dim branch = GetJsonPropertyString(templateDetails, "branch")
                    If String.IsNullOrWhiteSpace(branch) Then
                        branch = GetJsonPropertyString(templateDetails, "defaultBranch")
                    End If

                    Dim githubToken = GetJsonPropertyString(templateDetails, "githubToken")
                    If String.IsNullOrWhiteSpace(githubToken) Then
                        githubToken = GetJsonPropertyString(templateDetails, "token")
                    End If
                    If String.IsNullOrWhiteSpace(githubToken) Then
                        githubToken = GetJsonPropertyString(templateDetails, "accessToken")
                    End If
                    If String.IsNullOrWhiteSpace(githubToken) Then
                        githubToken = UnprotectValue(GetJsonPropertyString(templateDetails, "githubTokenEncrypted"))
                    End If

                    repositoryMapping.SetTemplateInfo(templateKey, repositoryUrl, oldMddName, branch, githubToken)
                End If
            Next

            If repositoryMapping.GetTemplateKeys().Count > 0 Then
                mappings(key) = repositoryMapping
            End If
        Next

        Return mappings
    End Function

    Private Shared Function LoadRepositoryMappingsJson() As String
        If File.Exists(RepositoryMappingsPath) Then
            Return File.ReadAllText(RepositoryMappingsPath)
        End If

        Using stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("MercurySurveyProgramming.repositories.json")
            If stream IsNot Nothing Then
                Using reader = New StreamReader(stream, Encoding.UTF8)
                    Return reader.ReadToEnd()
                End Using
            End If
        End Using

        Return "{" &
               """" & DefaultDimensionsRepositoryHost & """: {" &
               """classic"": {""repositoryUrl"": """ & DefaultClassicRepositoryUrl & """, ""branch"": """ & DefaultRepositoryBranch & """, ""oldMddName"": """ & DefaultClassicOldMddName & """}," &
               """modern"": {""repositoryUrl"": """ & DefaultModernRepositoryUrl & """, ""branch"": """ & DefaultRepositoryBranch & """, ""oldMddName"": """ & DefaultModernOldMddName & """}" &
               "}}"
    End Function

    Private Sub SaveRepositoryMappings()
        Try
            Directory.CreateDirectory(Path.GetDirectoryName(RepositoryMappingsPath))
            File.WriteAllText(RepositoryMappingsPath, SerializeRepositoryMappingsJson())
        Catch ex As Exception
            AppLogger.Error("Could not save repository mappings.", ex)
        End Try
    End Sub

    Private Function SerializeRepositoryMappingsJson() As String
        Dim lines = New List(Of String) From {"{"}
        Dim orderedMappings = RepositoryMappings.Keys.OrderBy(Function(key) key, StringComparer.OrdinalIgnoreCase).ToList()

        For index As Integer = 0 To orderedMappings.Count - 1
            Dim key = orderedMappings(index)
            Dim suffix = If(index = orderedMappings.Count - 1, String.Empty, ",")
            Dim mapping = RepositoryMappings(key)
            lines.Add("  """ & EscapeJsonString(key) & """: {")
            Dim templateKeys = mapping.GetTemplateKeys()

            For templateIndex As Integer = 0 To templateKeys.Count - 1
                Dim templateKey = templateKeys(templateIndex)
                Dim templateSuffix = If(templateIndex = templateKeys.Count - 1, String.Empty, ",")
                Dim templateInfo = mapping.GetTemplateInfo(templateKey)
                lines.Add("    """ & EscapeJsonString(templateKey) & """: {")
                lines.Add("      ""repositoryUrl"": """ & EscapeJsonString(templateInfo.RepositoryUrl) & """,")
                lines.Add("      ""branch"": """ & EscapeJsonString(templateInfo.Branch) & """,")
                lines.Add("      ""githubToken"": """",")
                lines.Add("      ""githubTokenEncrypted"": """ & EscapeJsonString(ProtectSharedValue(templateInfo.GithubToken)) & """,")
                lines.Add("      ""oldMddName"": """ & EscapeJsonString(templateInfo.OldMddName) & """")
                lines.Add("    }" & templateSuffix)
            Next

            lines.Add("  }" & suffix)
        Next

        lines.Add("}")
        Return String.Join(Environment.NewLine, lines.ToArray())
    End Function

    Private Shared Function NormalizeRepositoryMappingKey(value As String) As String
        Dim normalized = If(value, String.Empty).Trim().ToLowerInvariant()
        normalized = Regex.Replace(normalized, "^https?://", String.Empty)
        normalized = normalized.Trim("/"c, " "c)
        Return normalized
    End Function

    Private Shared Function GetRepositoryMappingStorageKey(value As String) As String
        Dim cleaned = NormalizeDimensionsLoginUrl(value)
        Dim uri As Uri = Nothing
        If Uri.TryCreate(cleaned, UriKind.Absolute, uri) AndAlso
            Regex.IsMatch(uri.Host, "^dimensions\d+\.mercuryanalytics\.com$", RegexOptions.IgnoreCase) Then
            Return uri.Host.ToLowerInvariant()
        End If

        Return NormalizeRepositoryMappingKey(cleaned)
    End Function

    Public Shared Function NormalizeTemplateKey(value As String) As String
        Dim cleaned = If(value, String.Empty).Trim().ToLowerInvariant()
        cleaned = Regex.Replace(cleaned, "[^a-z0-9_-]+", "_")
        cleaned = Regex.Replace(cleaned, "_+", "_").Trim("_"c, "-"c)
        Return cleaned
    End Function

    Private Shared Function CreateDimensionsUrlFromMappingKey(value As String) As String
        Dim cleaned = If(value, String.Empty).Trim()
        If String.IsNullOrWhiteSpace(cleaned) Then
            Return String.Empty
        End If

        Return NormalizeDimensionsLoginUrl(cleaned)
    End Function

    Private Shared Function NormalizeDimensionsLoginUrl(value As String) As String
        Dim cleaned = If(value, String.Empty).Trim()
        If String.IsNullOrWhiteSpace(cleaned) Then
            Return String.Empty
        End If

        If Not cleaned.StartsWith("http://", StringComparison.OrdinalIgnoreCase) AndAlso
            Not cleaned.StartsWith("https://", StringComparison.OrdinalIgnoreCase) Then
            cleaned = "http://" & cleaned.Trim("/"c, " "c)
        End If

        Dim uri As Uri = Nothing
        If Uri.TryCreate(cleaned, UriKind.Absolute, uri) Then
            If Regex.IsMatch(uri.Host, "^dimensions\d+\.mercuryanalytics\.com$", RegexOptions.IgnoreCase) AndAlso
                (String.IsNullOrWhiteSpace(uri.AbsolutePath) OrElse String.Equals(uri.AbsolutePath, "/", StringComparison.Ordinal)) Then
                Return "http://" & uri.Host.ToLowerInvariant() & "/SPSSMR/DimensionNet/"
            End If
        End If

        Return cleaned
    End Function

    Private Shared Function EscapeJsonString(value As String) As String
        Return If(value, String.Empty).Replace("\", "\\").Replace("""", "\""")
    End Function

    Private Shared Function UnescapeJsonString(value As String) As String
        Return If(value, String.Empty).Replace("\""", """").Replace("\\", "\")
    End Function

    Private Shared Function UnquoteJsonString(value As String) As String
        Dim trimmedValue = If(value, String.Empty).Trim()
        If trimmedValue.Length >= 2 AndAlso trimmedValue.StartsWith("""", StringComparison.Ordinal) AndAlso trimmedValue.EndsWith("""", StringComparison.Ordinal) Then
            Return UnescapeJsonString(trimmedValue.Substring(1, trimmedValue.Length - 2)).Trim()
        End If

        Return UnescapeJsonString(trimmedValue).Trim()
    End Function

    Private Shared Function GetJsonPropertyString(properties As Dictionary(Of String, String), propertyName As String) As String
        If properties.ContainsKey(propertyName) Then
            Return UnquoteJsonString(properties(propertyName))
        End If

        Return Nothing
    End Function

    Private Shared Function ParseUtcDate(value As String) As DateTime?
        If String.IsNullOrWhiteSpace(value) Then
            Return Nothing
        End If

        Dim parsedValue As DateTime
        If DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal Or DateTimeStyles.AdjustToUniversal, parsedValue) Then
            Return parsedValue
        End If

        Return Nothing
    End Function

    Private Shared Function ProtectValue(value As String) As String
        If String.IsNullOrWhiteSpace(value) Then
            Return String.Empty
        End If

        Try
            Dim plainBytes = Encoding.UTF8.GetBytes(value)
            Dim encryptedBytes = ProtectedData.Protect(plainBytes, Nothing, DataProtectionScope.CurrentUser)
            Return Convert.ToBase64String(encryptedBytes)
        Catch
            Return String.Empty
        End Try
    End Function

    Private Shared Function UnprotectValue(value As String) As String
        If String.IsNullOrWhiteSpace(value) Then
            Return String.Empty
        End If

        If value.StartsWith(SharedProtectedPrefix, StringComparison.OrdinalIgnoreCase) Then
            Return UnprotectSharedValue(value)
        End If

        Try
            Dim encryptedBytes = Convert.FromBase64String(value)
            Dim plainBytes = ProtectedData.Unprotect(encryptedBytes, Nothing, DataProtectionScope.CurrentUser)
            Return Encoding.UTF8.GetString(plainBytes)
        Catch
            Return String.Empty
        End Try
    End Function

    Private Shared Function LoadSharedConfigurationGithubToken() As String
        If Not File.Exists(SharedConfigurationTokenPath) Then
            Return String.Empty
        End If

        Try
            Dim rawText = File.ReadAllText(SharedConfigurationTokenPath).Trim()
            If String.IsNullOrWhiteSpace(rawText) Then
                Return String.Empty
            End If

            Dim properties = ParseSimpleTokenFile(rawText)
            If properties.ContainsKey("githubTokenEncrypted") Then
                Dim decrypted = UnprotectValue(properties("githubTokenEncrypted"))
                If Not String.IsNullOrWhiteSpace(decrypted) Then
                    Return decrypted
                End If
            End If

            If properties.ContainsKey("githubToken") Then
                Return properties("githubToken").Trim()
            End If

            If properties.ContainsKey("token") Then
                Return properties("token").Trim()
            End If

            Return rawText.Split({Convert.ToChar(13), Convert.ToChar(10)}, StringSplitOptions.RemoveEmptyEntries)(0).Trim()
        Catch ex As Exception
            AppLogger.Error("Could not read shared configuration GitHub token.", ex)
            Return String.Empty
        End Try
    End Function

    Private Shared Function ParseSimpleTokenFile(rawText As String) As Dictionary(Of String, String)
        Dim values = New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)

        For Each line As String In rawText.Split({Convert.ToChar(13), Convert.ToChar(10)}, StringSplitOptions.RemoveEmptyEntries)
            Dim cleanedLine = line.Trim()
            If String.IsNullOrWhiteSpace(cleanedLine) OrElse cleanedLine.StartsWith("#", StringComparison.Ordinal) Then
                Continue For
            End If

            Dim separatorIndex = cleanedLine.IndexOf("="c)
            If separatorIndex <= 0 Then
                Continue For
            End If

            values(cleanedLine.Substring(0, separatorIndex).Trim()) = cleanedLine.Substring(separatorIndex + 1).Trim()
        Next

        Return values
    End Function

    Private Shared Function ContainsAnyGithubToken(mappings As Dictionary(Of String, RepositoryTemplateMapping)) As Boolean
        If mappings Is Nothing Then
            Return False
        End If

        For Each mapping In mappings.Values
            If mapping Is Nothing Then
                Continue For
            End If

            For Each templateKey As String In mapping.GetTemplateKeys()
                If Not String.IsNullOrWhiteSpace(mapping.GetGithubToken(templateKey)) Then
                    Return True
                End If
            Next
        Next

        Return False
    End Function

    Private Shared Function ProtectSharedValue(value As String) As String
        If String.IsNullOrWhiteSpace(value) Then
            Return String.Empty
        End If

        Try
            Using aes = New AesManaged()
                aes.KeySize = 256
                aes.BlockSize = 128
                aes.Mode = CipherMode.CBC
                aes.Padding = PaddingMode.PKCS7
                aes.Key = GetSharedProtectionKey()
                aes.GenerateIV()

                Dim plainBytes = Encoding.UTF8.GetBytes(value)
                Using output = New MemoryStream()
                    output.Write(aes.IV, 0, aes.IV.Length)
                    Using crypto = New CryptoStream(output, aes.CreateEncryptor(), CryptoStreamMode.Write)
                        crypto.Write(plainBytes, 0, plainBytes.Length)
                        crypto.FlushFinalBlock()
                    End Using

                    Return SharedProtectedPrefix & Convert.ToBase64String(output.ToArray())
                End Using
            End Using
        Catch
            Return String.Empty
        End Try
    End Function

    Private Shared Function UnprotectSharedValue(value As String) As String
        Try
            Dim payload = value.Substring(SharedProtectedPrefix.Length)
            Dim allBytes = Convert.FromBase64String(payload)
            If allBytes.Length <= 16 Then
                Return String.Empty
            End If

            Dim iv(15) As Byte
            Dim cipherBytes(allBytes.Length - 17) As Byte
            Buffer.BlockCopy(allBytes, 0, iv, 0, iv.Length)
            Buffer.BlockCopy(allBytes, iv.Length, cipherBytes, 0, cipherBytes.Length)

            Using aes = New AesManaged()
                aes.KeySize = 256
                aes.BlockSize = 128
                aes.Mode = CipherMode.CBC
                aes.Padding = PaddingMode.PKCS7
                aes.Key = GetSharedProtectionKey()
                aes.IV = iv

                Using input = New MemoryStream(cipherBytes)
                    Using crypto = New CryptoStream(input, aes.CreateDecryptor(), CryptoStreamMode.Read)
                        Using reader = New StreamReader(crypto, Encoding.UTF8)
                            Return reader.ReadToEnd()
                        End Using
                    End Using
                End Using
            End Using
        Catch
            Return String.Empty
        End Try
    End Function

    Private Shared Function GetSharedProtectionKey() As Byte()
        Using sha = SHA256.Create()
            Return sha.ComputeHash(Encoding.UTF8.GetBytes(SharedProtectionPurpose))
        End Using
    End Function

    Private Shared Function ParseJsonObjectProperties(json As String) As Dictionary(Of String, String)
        Dim properties = New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)
        Dim text = If(json, String.Empty)
        Dim index = 0

        SkipWhiteSpace(text, index)
        If index < text.Length AndAlso text(index) = "{"c Then
            index += 1
        End If

        While index < text.Length
            SkipWhiteSpaceAndCommas(text, index)
            If index >= text.Length OrElse text(index) = "}"c Then
                Exit While
            End If

            If text(index) <> """"c Then
                index += 1
                Continue While
            End If

            Dim key = ReadJsonString(text, index)
            SkipWhiteSpace(text, index)
            If index >= text.Length OrElse text(index) <> ":"c Then
                Continue While
            End If

            index += 1
            SkipWhiteSpace(text, index)
            Dim valueStart = index
            Dim valueEnd = FindJsonValueEnd(text, index)

            If valueEnd > valueStart Then
                properties(key) = text.Substring(valueStart, valueEnd - valueStart).Trim()
            End If

            index = valueEnd
        End While

        Return properties
    End Function

    Private Shared Sub SkipWhiteSpace(text As String, ByRef index As Integer)
        While index < text.Length AndAlso Char.IsWhiteSpace(text(index))
            index += 1
        End While
    End Sub

    Private Shared Sub SkipWhiteSpaceAndCommas(text As String, ByRef index As Integer)
        While index < text.Length AndAlso (Char.IsWhiteSpace(text(index)) OrElse text(index) = ","c)
            index += 1
        End While
    End Sub

    Private Shared Function ReadJsonString(text As String, ByRef index As Integer) As String
        Dim builder = New StringBuilder()
        If index >= text.Length OrElse text(index) <> """"c Then
            Return String.Empty
        End If

        index += 1
        While index < text.Length
            Dim currentChar = text(index)
            If currentChar = "\"c AndAlso index + 1 < text.Length Then
                builder.Append(currentChar)
                index += 1
                builder.Append(text(index))
            ElseIf currentChar = """"c Then
                index += 1
                Return UnescapeJsonString(builder.ToString())
            Else
                builder.Append(currentChar)
            End If

            index += 1
        End While

        Return UnescapeJsonString(builder.ToString())
    End Function

    Private Shared Function FindJsonValueEnd(text As String, startIndex As Integer) As Integer
        If startIndex >= text.Length Then
            Return startIndex
        End If

        If text(startIndex) = """"c Then
            Dim tempIndex = startIndex
            ReadJsonString(text, tempIndex)
            Return tempIndex
        End If

        If text(startIndex) = "{"c Then
            Dim depth = 0
            Dim index = startIndex

            While index < text.Length
                If text(index) = """"c Then
                    ReadJsonString(text, index)
                    Continue While
                End If

                If text(index) = "{"c Then
                    depth += 1
                ElseIf text(index) = "}"c Then
                    depth -= 1
                    If depth = 0 Then
                        Return index + 1
                    End If
                End If

                index += 1
            End While

            Return text.Length
        End If

        Dim simpleIndex = startIndex
        While simpleIndex < text.Length AndAlso text(simpleIndex) <> ","c AndAlso text(simpleIndex) <> "}"c
            simpleIndex += 1
        End While

        Return simpleIndex
    End Function

    Private Shared Function ParseList(value As String) As List(Of String)
        Dim items = New List(Of String)()
        If String.IsNullOrWhiteSpace(value) Then
            Return items
        End If

        For Each item As String In value.Split(New String() {Environment.NewLine}, StringSplitOptions.RemoveEmptyEntries)
            Dim cleaned = item.Trim()
            If Not String.IsNullOrWhiteSpace(cleaned) AndAlso Not items.Contains(cleaned) Then
                items.Add(cleaned)
            End If
        Next

        Return items
    End Function

    Private Shared Function NormalizeUrls(urls As List(Of String)) As List(Of String)
        Dim normalized = New List(Of String)()
        If urls Is Nothing Then
            Return normalized
        End If

        For Each url As String In urls
            Dim cleaned = NormalizeDimensionsLoginUrl(url)
            If Not String.IsNullOrWhiteSpace(cleaned) AndAlso Not normalized.Contains(cleaned) Then
                normalized.Add(cleaned)
            End If
        Next

        Return normalized
    End Function

    Private Shared Function NormalizeSavedCredentials(credentials As Dictionary(Of String, SavedLoginCredential)) As Dictionary(Of String, SavedLoginCredential)
        Dim normalized = New Dictionary(Of String, SavedLoginCredential)(StringComparer.OrdinalIgnoreCase)
        If credentials Is Nothing Then
            Return normalized
        End If

        For Each item In credentials
            Dim normalizedKey = NormalizeRepositoryMappingKey(NormalizeDimensionsLoginUrl(item.Key))
            If String.IsNullOrWhiteSpace(normalizedKey) OrElse item.Value Is Nothing Then
                Continue For
            End If

            normalized(normalizedKey) = New SavedLoginCredential With {
                .Username = If(item.Value.Username, String.Empty),
                .PasswordEncrypted = If(item.Value.PasswordEncrypted, String.Empty)
            }
        Next

        Return normalized
    End Function

    Private Shared Function ParseUserLoginRecordsJson(json As String) As List(Of UserLoginRecord)
        Dim records = New List(Of UserLoginRecord)()
        If String.IsNullOrWhiteSpace(json) Then
            Return records
        End If

        Dim rootProperties = ParseJsonObjectProperties(json)
        For Each rootProperty In rootProperties
            Dim details = ParseJsonObjectProperties(rootProperty.Value)
            Dim username = GetJsonPropertyString(details, "username")
            If String.IsNullOrWhiteSpace(username) Then
                username = rootProperty.Key
            End If

            Dim cleanedUsername = NormalizeSuperUserName(username)
            If String.IsNullOrWhiteSpace(cleanedUsername) Then
                Continue For
            End If

            Dim lastLoginUtc = ParseUtcDate(GetJsonPropertyString(details, "lastLoginUtc"))
            Dim lastLoginLocal = ParseLocalDate(GetJsonPropertyString(details, "lastLoginLocal"))

            records.Add(New UserLoginRecord With {
                .Username = cleanedUsername,
                .LastLoginUtc = If(lastLoginUtc.HasValue, lastLoginUtc.Value, DateTime.MinValue),
                .LastLoginLocal = If(lastLoginLocal.HasValue, lastLoginLocal.Value, DateTime.MinValue),
                .Version = GetJsonPropertyString(details, "version"),
                .Machine = GetJsonPropertyString(details, "machine"),
                .DimensionsUrl = GetJsonPropertyString(details, "dimensionsUrl")
            })
        Next

        Return records.OrderByDescending(Function(record) record.LastLoginUtc).ThenBy(Function(record) record.Username, StringComparer.OrdinalIgnoreCase).ToList()
    End Function

    Private Shared Function SerializeUserLoginRecordsJson(records As List(Of UserLoginRecord)) As String
        Dim normalizedRecords = If(records, New List(Of UserLoginRecord)()).
            Where(Function(record) record IsNot Nothing AndAlso Not String.IsNullOrWhiteSpace(record.Username)).
            GroupBy(Function(record) NormalizeSuperUserName(record.Username), StringComparer.OrdinalIgnoreCase).
            Select(Function(group) group.OrderByDescending(Function(record) record.LastLoginUtc).First()).
            OrderBy(Function(record) NormalizeSuperUserName(record.Username), StringComparer.OrdinalIgnoreCase).
            ToList()

        Dim lines = New List(Of String) From {"{"}
        For index As Integer = 0 To normalizedRecords.Count - 1
            Dim record = normalizedRecords(index)
            Dim username = NormalizeSuperUserName(record.Username)
            Dim suffix = If(index = normalizedRecords.Count - 1, String.Empty, ",")
            Dim utcValue = If(record.LastLoginUtc = DateTime.MinValue, String.Empty, record.LastLoginUtc.ToUniversalTime().ToString("o"))
            Dim localValue = If(record.LastLoginLocal = DateTime.MinValue, String.Empty, record.LastLoginLocal.ToString("yyyy-MM-dd HH:mm:ss"))

            lines.Add("  """ & EscapeJsonString(username) & """: {")
            lines.Add("    ""username"": """ & EscapeJsonString(username) & """,")
            lines.Add("    ""lastLoginUtc"": """ & EscapeJsonString(utcValue) & """,")
            lines.Add("    ""lastLoginLocal"": """ & EscapeJsonString(localValue) & """,")
            lines.Add("    ""version"": """ & EscapeJsonString(record.Version) & """,")
            lines.Add("    ""machine"": """ & EscapeJsonString(record.Machine) & """,")
            lines.Add("    ""dimensionsUrl"": """ & EscapeJsonString(record.DimensionsUrl) & """")
            lines.Add("  }" & suffix)
        Next

        lines.Add("}")
        Return String.Join(Environment.NewLine, lines.ToArray())
    End Function

    Private Shared Function ParseLocalDate(value As String) As DateTime?
        If String.IsNullOrWhiteSpace(value) Then
            Return Nothing
        End If

        Dim parsedValue As DateTime
        If DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, parsedValue) Then
            Return parsedValue
        End If

        Return Nothing
    End Function
    Private Shared Function NormalizeSuperUsers(users As List(Of String)) As List(Of String)
        Dim normalized = New List(Of String)()
        If users Is Nothing Then
            Return normalized
        End If

        For Each username As String In users
            Dim cleaned = NormalizeSuperUserName(username)
            If Not String.IsNullOrWhiteSpace(cleaned) AndAlso Not normalized.Contains(cleaned) Then
                normalized.Add(cleaned)
            End If
        Next

        Return normalized
    End Function

    Private Shared Function NormalizeSuperUserName(username As String) As String
        Return If(username, String.Empty).Trim().ToLowerInvariant()
    End Function

    Private Shared Function ParseJsonStringArray(json As String) As List(Of String)
        Dim users = New List(Of String)()
        For Each match As Match In Regex.Matches(If(json, String.Empty), """(?<value>(?:\\.|[^""])*)""", RegexOptions.Singleline)
            Dim username = UnescapeJsonString(match.Groups("value").Value).Trim()
            If Not String.IsNullOrWhiteSpace(username) Then
                users.Add(username)
            End If
        Next

        Return users
    End Function

    Private Shared Function SerializeJsonStringArray(values As List(Of String)) As String
        Dim normalizedValues = NormalizeSuperUsers(values)
        Dim lines = New List(Of String) From {"["}

        For index As Integer = 0 To normalizedValues.Count - 1
            Dim suffix = If(index = normalizedValues.Count - 1, String.Empty, ",")
            lines.Add("  """ & EscapeJsonString(normalizedValues(index)) & """" & suffix)
        Next

        lines.Add("]")
        Return String.Join(Environment.NewLine, lines.ToArray())
    End Function
End Class

Public Class RepositoryTemplateMapping
    Public Property Templates As New Dictionary(Of String, RepositoryTemplateInfo)(StringComparer.OrdinalIgnoreCase)

    Public Property ClassicRepositoryUrl As String
        Get
            Return GetRepositoryUrl("classic")
        End Get
        Set(value As String)
            SetRepositoryUrl("classic", value)
        End Set
    End Property

    Public Property ModernRepositoryUrl As String
        Get
            Return GetRepositoryUrl("modern")
        End Get
        Set(value As String)
            SetRepositoryUrl("modern", value)
        End Set
    End Property

    Public Sub SetRepositoryUrl(templateKey As String, repositoryUrl As String)
        SetTemplateInfo(templateKey, repositoryUrl, GetOldMddName(templateKey), GetBranch(templateKey), GetGithubToken(templateKey))
    End Sub

    Public Sub SetTemplateInfo(templateKey As String, repositoryUrl As String, oldMddName As String)
        SetTemplateInfo(templateKey, repositoryUrl, oldMddName, GetBranch(templateKey), GetGithubToken(templateKey))
    End Sub

    Public Sub SetTemplateInfo(templateKey As String, repositoryUrl As String, oldMddName As String, branch As String)
        SetTemplateInfo(templateKey, repositoryUrl, oldMddName, branch, GetGithubToken(templateKey))
    End Sub

    Public Sub SetTemplateInfo(templateKey As String, repositoryUrl As String, oldMddName As String, branch As String, githubToken As String)
        Dim cleanedKey = If(templateKey, String.Empty).Trim().ToLowerInvariant()
        Dim cleanedUrl = If(repositoryUrl, String.Empty).Trim()
        Dim cleanedOldMddName = If(oldMddName, String.Empty).Trim()
        Dim cleanedBranch = If(branch, String.Empty).Trim()
        Dim cleanedGithubToken = If(githubToken, String.Empty).Trim()

        If String.IsNullOrWhiteSpace(cleanedKey) OrElse String.IsNullOrWhiteSpace(cleanedUrl) Then
            Return
        End If

        Templates(cleanedKey) = New RepositoryTemplateInfo With {
            .RepositoryUrl = cleanedUrl,
            .OldMddName = cleanedOldMddName,
            .Branch = cleanedBranch,
            .GithubToken = cleanedGithubToken
        }
    End Sub

    Public Function GetRepositoryUrl(templateKey As String) As String
        Dim templateInfo = GetTemplateInfo(templateKey)
        If templateInfo IsNot Nothing Then
            Return templateInfo.RepositoryUrl
        End If

        Return Nothing
    End Function

    Public Function GetOldMddName(templateKey As String) As String
        Dim templateInfo = GetTemplateInfo(templateKey)
        If templateInfo IsNot Nothing Then
            Return templateInfo.OldMddName
        End If

        Return Nothing
    End Function

    Public Function GetBranch(templateKey As String) As String
        Dim templateInfo = GetTemplateInfo(templateKey)
        If templateInfo IsNot Nothing Then
            Return templateInfo.Branch
        End If

        Return Nothing
    End Function

    Public Function GetGithubToken(templateKey As String) As String
        Dim templateInfo = GetTemplateInfo(templateKey)
        If templateInfo IsNot Nothing Then
            Return templateInfo.GithubToken
        End If

        Return Nothing
    End Function

    Public Function GetTemplateInfo(templateKey As String) As RepositoryTemplateInfo
        Dim cleanedKey = If(templateKey, String.Empty).Trim().ToLowerInvariant()
        If String.IsNullOrWhiteSpace(cleanedKey) Then
            cleanedKey = "classic"
        End If

        If Templates IsNot Nothing AndAlso Templates.ContainsKey(cleanedKey) Then
            Return Templates(cleanedKey)
        End If

        Return Nothing
    End Function

    Public Sub RemoveTemplate(templateKey As String)
        Dim cleanedKey = If(templateKey, String.Empty).Trim().ToLowerInvariant()
        If Templates Is Nothing OrElse String.IsNullOrWhiteSpace(cleanedKey) Then
            Return
        End If

        If Templates.ContainsKey(cleanedKey) Then
            Templates.Remove(cleanedKey)
        End If
    End Sub

    Public Function GetTemplateKeys() As List(Of String)
        If Templates Is Nothing Then
            Return New List(Of String)()
        End If

        Return Templates.Keys.OrderBy(Function(key) GetTemplateSortValue(key)).ThenBy(Function(key) key).ToList()
    End Function

    Private Shared Function GetTemplateSortValue(templateKey As String) As Integer
        If String.Equals(templateKey, "classic", StringComparison.OrdinalIgnoreCase) Then
            Return 0
        End If

        If String.Equals(templateKey, "modern", StringComparison.OrdinalIgnoreCase) Then
            Return 1
        End If

        Return 10
    End Function
End Class

Public Class RepositoryTemplateInfo
    Public Property RepositoryUrl As String
    Public Property OldMddName As String
    Public Property Branch As String
    Public Property GithubToken As String
End Class

Public Class RepositoryAccessInfo
    Public Property RepositoryUrl As String
    Public Property Branch As String
    Public Property GithubToken As String
End Class

Public Class SavedLoginCredential
    Public Property Username As String
    Public Property PasswordEncrypted As String
End Class

Public Class UserLoginRecord
    Public Property Username As String
    Public Property LastLoginUtc As DateTime
    Public Property LastLoginLocal As DateTime
    Public Property Version As String
    Public Property Machine As String
    Public Property DimensionsUrl As String
End Class

