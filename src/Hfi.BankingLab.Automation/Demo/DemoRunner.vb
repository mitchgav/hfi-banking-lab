Imports System
Imports System.Diagnostics
Imports System.Globalization
Imports System.Linq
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
        Public Function Run() As Integer

            Dim timer = Stopwatch.StartNew()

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

                Using driver As New ChromeDriver()

                    driver.Manage().Window.Maximize()

                    Dim demoPortal As New DemoPortalClient(
                        driver, _baseUrl)

                    Dim extractionClient As New PortalClient(
                        driver, _baseUrl)

                    Dim evaluator As New CreditReviewEvaluator()

                    ' Initialize an isolated demonstration dataset.
                    Dim queueUrl = demoPortal.InitializeRun()

                    Console.WriteLine()
                    Console.WriteLine($"Work queue: {queueUrl}")

                    Dim reviewUrls =
                        demoPortal.GetPendingReviewUrls(queueUrl)

                    Console.WriteLine(
                        $"Pending reviews: {reviewUrls.Count}")

                    For Each reviewUrl In reviewUrls

                        attemptedCount += 1

                        Try

                            ' Extract customer and financial data
                            ' directly from the browser DOM.
                            Dim review =
                                extractionClient.GetCreditReview(
                                    reviewUrl)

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

                            Console.WriteLine(
                                $"Recommendation: {recommendation}")

                            Console.WriteLine(
                                $"Risk exceptions: {riskExceptions.Count}")

                            For Each finding In exceptions

                                Console.WriteLine(
                                    $"  {finding.ExceptionType}: " &
                                    finding.Description)

                            Next

                            ' Enter findings through the legacy form.
                            demoPortal.PopulateReviewForm(
                                recommendation, notes)

                            ' Submit using the application's normal
                            ' browser-based write mechanism.
                            Dim submission =
                                demoPortal.SubmitReviewForm()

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

                        Catch ex As Exception

                            failedCount += 1

                            Console.WriteLine(
                                $"TECHNICAL ERROR: {ex.Message}")

                            Console.WriteLine(
                                $"Review URL: {reviewUrl}")

                        End Try

                    Next

                    ' Return to the work queue so the operator can
                    ' inspect the final state of the demonstration.
                    driver.Navigate().GoToUrl(queueUrl)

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

                    ' Local development only: allow inspection
                    ' before disposing of the browser session.
                    Console.WriteLine()
                    Console.WriteLine(
                        "Press Enter to close the browser.")

                    Console.ReadLine()

                    Return If(
                        failedCount = 0 AndAlso
                        rejectedCount = 0 AndAlso
                        reviewUrls.Count > 0 AndAlso
                        verifiedCount = reviewUrls.Count,
                        0, 1)

                End Using

            Catch ex As Exception

                timer.Stop()

                Console.WriteLine(
                    $"FATAL ERROR: {ex.Message}")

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
