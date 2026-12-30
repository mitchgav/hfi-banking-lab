Imports System
Imports System.Collections.Generic
Imports System.IO
Imports System.Text.Json
Imports System.Threading
Imports OpenQA.Selenium

Namespace Demo

    ''' <summary>
    ''' Represents a structured automation execution event.
    ''' </summary>
    Public Class DemoProgressEvent

        Public Property Sequence As Integer
        Public Property Timestamp As DateTimeOffset
        Public Property Stage As String
        Public Property Level As String
        Public Property Message As String
        Public Property ReviewId As Integer?
        Public Property Screenshot As String

    End Class

    ''' <summary>
    ''' Captures browser screenshots and structured execution
    ''' events for consumption by the demonstration dashboard.
    ''' </summary>
    Public Class DemoProgressReporter

        Private ReadOnly _runId As Guid
        Private ReadOnly _runDirectory As String
        Private ReadOnly _screenshotDirectory As String
        Private ReadOnly _progressPath As String
        Private ReadOnly _presentationDelayMs As Integer

        Private ReadOnly _events As New List(Of DemoProgressEvent)

        Private ReadOnly _startedAt As DateTimeOffset =
            DateTimeOffset.UtcNow

        Private _sequence As Integer = 0
        Private _status As String = "Running"

        Private Shared ReadOnly JsonOptions As New JsonSerializerOptions With {
            .WriteIndented = True,
            .PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        }

        Public Sub New(
            runId As Guid,
            outputDirectory As String,
            Optional presentationDelayMs As Integer = 1000)

            If presentationDelayMs < 0 Then

                Throw New ArgumentOutOfRangeException(
                    NameOf(presentationDelayMs))

            End If

            _runId = runId
            _presentationDelayMs = presentationDelayMs

            _runDirectory = Path.Combine(
                outputDirectory,
                runId.ToString())

            _screenshotDirectory = Path.Combine(
                _runDirectory,
                "screenshots")

            _progressPath = Path.Combine(
                _runDirectory,
                "progress.json")

            Directory.CreateDirectory(
                _screenshotDirectory)

            SaveProgress()

        End Sub

        Public ReadOnly Property RunDirectory As String
            Get
                Return _runDirectory
            End Get
        End Property

        ''' <summary>
        ''' Records an execution event and optionally captures
        ''' the current browser viewport.
        ''' </summary>
        Public Sub Report(
            stage As String,
            message As String,
            Optional level As String = "Info",
            Optional reviewId As Integer? = Nothing,
            Optional driver As IWebDriver = Nothing)

            _sequence += 1

            Dim screenshotPath As String = Nothing

            If driver IsNot Nothing Then

                screenshotPath = CaptureScreenshot(driver)

            End If

            Dim progressEvent As New DemoProgressEvent With {
                .Sequence = _sequence,
                .Timestamp = DateTimeOffset.UtcNow,
                .Stage = stage,
                .Level = level,
                .Message = message,
                .ReviewId = reviewId,
                .Screenshot = screenshotPath
            }

            _events.Add(progressEvent)

            SaveProgress()

            Console.WriteLine(
                $"[{level.ToUpperInvariant()}] {message}")

            ' Presentation pacing is independent of Selenium's
            ' synchronization and business processing logic.
            If screenshotPath IsNot Nothing AndAlso
               _presentationDelayMs > 0 Then

                Thread.Sleep(_presentationDelayMs)

            End If

        End Sub

        ''' <summary>
        ''' Records the terminal execution status.
        ''' </summary>
        Public Sub Complete(succeeded As Boolean)

            _status = If(
                succeeded,
                "Succeeded",
                "Failed")

            SaveProgress()

        End Sub

        ''' <summary>
        ''' Captures a genuine screenshot using Selenium's
        ''' screenshot interface.
        ''' </summary>
        Private Function CaptureScreenshot(
            driver As IWebDriver) As String

            Dim screenshotDriver =
                TryCast(driver, ITakesScreenshot)

            If screenshotDriver Is Nothing Then

                Throw New NotSupportedException(
                    "The browser driver does not support screenshots.")

            End If

            Dim fileName = $"{_sequence:D4}.png"

            Dim fullPath = Path.Combine(
                _screenshotDirectory,
                fileName)

            Dim screenshot =
                screenshotDriver.GetScreenshot()

            screenshot.SaveAsFile(fullPath)

            ' Store a portable relative path for the dashboard.
            Return $"screenshots/{fileName}"

        End Function

        ''' <summary>
        ''' Publishes a complete JSON snapshot of the current
        ''' execution state.
        ''' </summary>
        Private Sub SaveProgress()

            Dim snapshot = New With {
                .RunId = _runId,
                .Status = _status,
                .StartedAt = _startedAt,
                .UpdatedAt = DateTimeOffset.UtcNow,
                .Events = _events
            }

            Dim json = JsonSerializer.Serialize(
                snapshot,
                JsonOptions)

            ' Write to a temporary file before replacing the
            ' published snapshot to avoid exposing partial JSON.
            Dim temporaryPath = _progressPath & ".tmp"

            File.WriteAllText(
                temporaryPath,
                json)

            File.Move(
                temporaryPath,
                _progressPath,
                overwrite:=True)

        End Sub

    End Class

End Namespace
