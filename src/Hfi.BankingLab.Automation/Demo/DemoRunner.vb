Imports System
Imports System.Diagnostics
Imports System.Globalization
Imports System.Linq
Imports System.IO
Imports OpenQA.Selenium.Chrome

Namespace Demo

    ''' <summary>
    ''' Orchestrates the interactive credit review demonstration
    ''' using Selenium and the existing business rule evaluator.
    ''' </summary>
    Public Class DemoRunner

        Private ReadOnly _baseUrl As String

        ' Match the deterministic dataset in DemoSeedData.cs.
        Private Shared ReadOnly SimulationDate As New DateTime(
            2026, 12, 27)

        Public Sub New(baseUrl As String)
            _baseUrl = baseUrl
        End Sub

        ''' <summary>
        ''' Executes the browser automation and returns a process
        ''' exit code indicating overall execution success.
        ''' </summary>
        Public Function Run(
            Optional existingRunId As Guid? = Nothing,
            Optional unattended As Boolean = False) As Integer

            Dim timer = Stopwatch.StartNew()
            Dim reporter As DemoProgressReporter = Nothing

            Dim attemptedCount As Integer = 0
            Dim verifiedCount As Integer = 0
            Dim routineCount As Integer = 0
            Dim manualCount As Integer = 0
            Dim rejectedCount As Integer = 0
            Dim failedCount As Integer = 0

            Console.WriteLine("HFI Banking Lab")
            Console.WriteLine("Interactive Selenium Demonstration")
            Console.WriteLine(
                $"Simulation date: {SimulationDate:yyyy-MM-dd}")

            Try

                Dim outputDirectory = Path.Combine(
                    Directory.GetCurrentDirectory(), "artifacts", "demo-runs")

                If unattended AndAlso Not existingRunId.HasValue Then
                    Throw New ArgumentException("Unattended execution requires a run ID.")
                End If

                ' Publish startup progress before initializing Chrome.
                If existingRunId.HasValue Then
                    reporter = New DemoProgressReporter(
                        existingRunId.Value, outputDirectory, presentationDelayMs:=1000)
                    reporter.Report("BrowserStarting", "Initializing Chrome WebDriver.")
                End If

                Dim options As New ChromeOptions()
                If unattended Then
                    options.AddArgument("--headless=new")
                    options.AddArgument("--window-size=1440,1000")
                End If

                ' The container ships matching Chrome and ChromeDriver
                ' binaries. Avoid Selenium Manager downloads at runtime.
                Dim containerMode = String.Equals(
                    Environment.GetEnvironmentVariable("HFI_CONTAINER"),
                    "1", StringComparison.Ordinal)

                If containerMode Then
                    If Not unattended Then
                        Throw New InvalidOperationException(
                            "Container execution must be unattended.")
                    End If

                    options.BinaryLocation = "/opt/chrome/chrome"

                    ' Azure jobs have limited shared memory. Chrome runs
                    ' as a non-root user inside a disposable, isolated
                    ' container and navigates only to the synthetic portal.
                    options.AddArgument("--disable-dev-shm-usage")
                    options.AddArgument("--no-sandbox")
                End If

                ' Preserve Selenium Manager for ordinary Windows runs.
                Using driver As ChromeDriver = If(
                    containerMode,
                    New ChromeDriver(
                        ChromeDriverService.CreateDefaultService(
                            "/opt/chromedriver"), options),
                    New ChromeDriver(options))

                    If Not unattended Then
                        driver.Manage().Window.Maximize()
                    End If

                    Dim demoPortal As New DemoPortalClient(
                        driver, _baseUrl)

                    Dim extractionClient As New PortalClient(
                        driver, _baseUrl)

                    Dim evaluator As New CreditReviewEvaluator()

                    Dim queueUrl As String

                    If existingRunId.HasValue Then
                        ' Attach to the dataset allocated by the portal.
                        queueUrl = $"{_baseUrl.TrimEnd("/"c)}/Demo/LegacyQueue/{existingRunId.Value:D}"
                        driver.Navigate().GoToUrl(queueUrl)
                        Dim queueWait As New OpenQA.Selenium.Support.UI.WebDriverWait(
                            driver, TimeSpan.FromSeconds(10))
                        queueWait.Until(Function(d) d.FindElement(
                            OpenQA.Selenium.By.Id("credit-reviews-table")))
                    Else
                        ' Preserve browser-based initialization for manual runs.
                        queueUrl = demoPortal.InitializeRun()
                        Dim queueUri As New Uri(queueUrl)
                        Dim runId = Guid.Parse(queueUri.Segments.Last().Trim("/"c))
                        reporter = New DemoProgressReporter(
                            runId, outputDirectory, presentationDelayMs:=1000)
                    End If

                    reporter.Report(
                        "RunInitialized",
                        "Isolated demonstration initialized.",
                        driver:=driver)

                    Console.WriteLine()
                    Console.WriteLine($"Work queue: {queueUrl}")

                    Dim reviewUrls =
                        demoPortal.GetPendingReviewUrls(queueUrl)

                    reporter.Report(
                        "QueueLoaded",
                        $"Found {reviewUrls.Count} pending credit reviews.",
                        driver:=driver)

                    Console.WriteLine(
                        $"Pending reviews: {reviewUrls.Count}")

                    For Each reviewUrl In reviewUrls

                        attemptedCount += 1
                        Dim currentReviewId As Integer? = Nothing

                        Try

                            ' Extract customer and financial data
                            ' directly from the browser DOM.
                            Dim review =
                                extractionClient.GetCreditReview(
                                    reviewUrl)

                            currentReviewId = review.ReviewId

                            reporter.Report(
                                "ReviewExtracted",
                                $"Extracted credit review for {review.CompanyName}.",
                                reviewId:=review.ReviewId,
                                driver:=driver)

                            Console.WriteLine()
                            Console.WriteLine(
                                $"[{attemptedCount}/{reviewUrls.Count}] " &
                                $"{review.ReviewId} | {review.CompanyName}")

                            ' Apply existing credit review business rules.
                            Dim exceptions = evaluator.Evaluate(
                                review, SimulationDate)

                            ' Overdue status triggers the automation.
                            ' Additional exceptions require manual review.
                            Dim riskExceptions = exceptions.
                                Where(Function(e)
                                          Return e.ExceptionType <>
                                              "ReviewOverdue"
                                      End Function).
                                ToList()

                            Dim recommendation = If(
                                riskExceptions.Count = 0,
                                "RoutineReview",
                                "ManualReview")

                            Dim notes = BuildReviewNotes(
                                review,
                                evaluator,
                                exceptions,
                                recommendation)

                            reporter.Report(
                                "ReviewEvaluated",
                                $"Recommendation: {recommendation}. Risk exceptions: {riskExceptions.Count}.",
                                level:=If(riskExceptions.Count > 0, "Warning", "Info"),
                                reviewId:=review.ReviewId)

                            Console.WriteLine(
                                $"Recommendation: {recommendation}")

                            Console.WriteLine(
                                $"Risk exceptions: {riskExceptions.Count}")

                            For Each finding In exceptions

                                Console.WriteLine(
                                    $"  {finding.ExceptionType}: " &
                                    finding.Description)

                                reporter.Report(
                                    "BusinessFinding",
                                    $"{finding.ExceptionType}: {finding.Description}",
                                    level:=If(finding.ExceptionType = "ReviewOverdue", "Info", "Warning"),
                                    reviewId:=review.ReviewId)

                            Next

                            ' Enter findings through the legacy form.
                            demoPortal.PopulateReviewForm(
                                recommendation, notes)

                            reporter.Report(
                                "FormPopulated",
                                $"Entered review findings for {review.CompanyName}.",
                                reviewId:=review.ReviewId,
                                driver:=driver)

                            ' Submit using the application's normal
                            ' browser-based write mechanism.
                            Dim submission =
                                demoPortal.SubmitReviewForm()

                            reporter.Report(
                                If(submission.Succeeded, "ReviewSubmitted", "SubmissionRejected"),
                                submission.Message,
                                level:=If(submission.Succeeded, "Info", "Error"),
                                reviewId:=review.ReviewId,
                                driver:=driver)

                            Console.WriteLine(
                                $"Submission: {submission.Message}")

                            If Not submission.Succeeded Then

                                rejectedCount += 1

                                Console.WriteLine(
                                    "Submission rejected.")

                                Continue For

                            End If

                            ' Verify stored values through a fresh
                            ' browser request before counting success.
                            If Not demoPortal.VerifySubmission(
                                recommendation, notes) Then

                                Throw New InvalidOperationException(
                                    "Recorded findings could not be verified.")

                            End If

                            verifiedCount += 1

                            If recommendation = "RoutineReview" Then
                                routineCount += 1
                            Else
                                manualCount += 1
                            End If

                            Console.WriteLine(
                                "Verification: PASSED")

                            reporter.Report(
                                "SubmissionVerified",
                                $"Verified recorded findings for {review.CompanyName}.",
                                level:="Success",
                                reviewId:=review.ReviewId,
                                driver:=driver)

                        Catch ex As Exception

                            failedCount += 1

                            reporter.Report(
                                "TechnicalFailure",
                                $"Review processing failed: {ex.Message}",
                                level:="Error",
                                reviewId:=currentReviewId)

                            Console.WriteLine(
                                $"TECHNICAL ERROR: {ex.Message}")

                            Console.WriteLine(
                                $"Review URL: {reviewUrl}")

                        End Try

                    Next

                    ' Return to the work queue so the operator can
                    ' inspect the final state of the demonstration.
                    driver.Navigate().GoToUrl(queueUrl)

                    Dim runSucceeded =
                        failedCount = 0 AndAlso
                        rejectedCount = 0 AndAlso
                        reviewUrls.Count > 0 AndAlso
                        verifiedCount = reviewUrls.Count

                    reporter.Report(
                        "RunCompleted",
                        $"Verified {verifiedCount} of {reviewUrls.Count} reviews. " &
                        $"Routine: {routineCount}. Manual: {manualCount}. " &
                        $"Rejected: {rejectedCount}. Failures: {failedCount}.",
                        level:=If(runSucceeded, "Success", "Error"),
                        driver:=driver)

                    reporter.Complete(runSucceeded)
                    Console.WriteLine($"Progress artifacts: {reporter.RunDirectory}")

                    timer.Stop()

                    Console.WriteLine()
                    Console.WriteLine(
                        "========================================")
                    Console.WriteLine("DEMONSTRATION SUMMARY")
                    Console.WriteLine(
                        "========================================")

                    Console.WriteLine(
                        $"Reviews selected: {reviewUrls.Count}")

                    Console.WriteLine(
                        $"Reviews attempted: {attemptedCount}")

                    Console.WriteLine(
                        $"Verified submissions: {verifiedCount}")

                    Console.WriteLine(
                        $"Routine reviews: {routineCount}")

                    Console.WriteLine(
                        $"Manual reviews required: {manualCount}")

                    Console.WriteLine(
                        $"Rejected submissions: {rejectedCount}")

                    Console.WriteLine(
                        $"Technical failures: {failedCount}")

                    Console.WriteLine(
                        $"Execution time: {timer.Elapsed.TotalSeconds:F2} seconds")

                    Console.WriteLine(
                        $"Work queue: {queueUrl}")

                    Console.WriteLine(
                        "========================================")

                    ' Only interactive operators need to inspect the open browser.
                    If Not unattended Then
                        Console.WriteLine()
                        Console.WriteLine("Press Enter to close the browser.")
                        Console.ReadLine()
                    End If

                    Return If(runSucceeded, 0, 1)

                End Using

            Catch ex As Exception

                timer.Stop()

                Console.WriteLine(
                    $"FATAL ERROR: {ex.Message}")

                If reporter IsNot Nothing Then
                    Try
                        reporter.Report("FatalError", ex.Message, level:="Error")
                        reporter.Complete(False)
                    Catch reportingException As Exception
                        Console.WriteLine(
                            $"Unable to publish final progress: {reportingException.Message}")
                    End Try
                End If

                Return 1

            End Try

        End Function

        ''' <summary>
        ''' Converts evaluated financial data and business exceptions
        ''' into deterministic, human-readable review findings.
        ''' </summary>
        Private Shared Function BuildReviewNotes(
            review As CreditReview,
            evaluator As CreditReviewEvaluator,
            exceptions As List(Of ReviewException),
            recommendation As String) As String

            Dim culture = CultureInfo.InvariantCulture

            Dim lines As New List(Of String) From {
                $"Automated credit review - {SimulationDate:yyyy-MM-dd}",
                $"Customer: {review.CompanyName}",
                $"Facility: {review.FacilityNumber}",
                "Credit limit: $" &
                    review.CreditLimit.ToString("N2", culture),
                "Outstanding balance: $" &
                    review.OutstandingBalance.ToString("N2", culture)
            }

            If review.HasFinancialStatements AndAlso
               review.AnnualCashFlow.HasValue AndAlso
               review.AnnualDebtService.HasValue AndAlso
               review.AnnualDebtService.Value > 0D Then

                Dim dscr = evaluator.CalculateDscr(
                    review.AnnualCashFlow.Value,
                    review.AnnualDebtService.Value)

                lines.Add(
                    "Calculated DSCR: " &
                    dscr.ToString("F2", culture))

                lines.Add(
                    "Minimum DSCR: " &
                    review.MinimumDscr.ToString("F2", culture))

            Else

                lines.Add("DSCR unavailable.")

            End If

            lines.Add("")
            lines.Add("Findings:")

            For Each finding In exceptions

                lines.Add($"- {finding.Description}")

            Next

            If exceptions.Count = 0 Then
                lines.Add("- No exceptions detected.")
            End If

            lines.Add("")

            If recommendation = "RoutineReview" Then

                lines.Add(
                    "Recommendation: Routine review. " &
                    "No additional risk exceptions detected.")

            Else

                lines.Add(
                    "Recommendation: Manual review required. " &
                    "Escalate findings to the responsible reviewer.")

            End If

            Return String.Join(vbLf, lines)

        End Function

    End Class

End Namespace
