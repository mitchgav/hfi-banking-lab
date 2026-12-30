
Imports System
Imports System.Collections.Generic
Imports System.Diagnostics
Imports System.Linq
Imports OpenQA.Selenium.Chrome

Module Program

    Sub Main(args As String())

        Const baseUrl As String = "http://localhost:5253"

        ' ==========================================
        ' Interactive demonstration execution
        ' ==========================================

        ' Demonstration mode operates independently
        ' of the existing SQL-backed automation workflow.
        If args.Any(Function(arg) arg.Equals(
            "--demo", StringComparison.OrdinalIgnoreCase)) Then

            Dim unattended = args.Any(Function(arg) arg.Equals(
                "--unattended", StringComparison.OrdinalIgnoreCase))

            Dim runIdArgumentIndex = Array.FindIndex(
                args,
                Function(arg) arg.Equals(
                    "--run-id", StringComparison.OrdinalIgnoreCase))

            Dim demoRunId As Guid? = Nothing

            ' Validate externally supplied demonstration identifiers.
            If runIdArgumentIndex >= 0 Then

                Dim parsedRunId As Guid

                If runIdArgumentIndex + 1 >= args.Length OrElse
                   Not Guid.TryParse(
                       args(runIdArgumentIndex + 1),
                       parsedRunId) Then

                    Console.Error.WriteLine(
                        "A valid GUID must follow --run-id.")

                    Environment.ExitCode = 2
                    Return

                End If

                demoRunId = parsedRunId

            End If

            ' Unattended executions require a pre-initialized run
            ' so the dashboard can monitor the correct artifacts.
            If unattended AndAlso Not demoRunId.HasValue Then

                Console.Error.WriteLine(
                    "Unattended execution requires --run-id.")

                Environment.ExitCode = 2
                Return

            End If

            Dim runner As New Demo.DemoRunner(baseUrl)

            Environment.ExitCode = runner.Run(
                existingRunId:=demoRunId,
                unattended:=unattended)

            Return

        End If

        ' ==========================================
        ' SQL-backed credit review automation
        ' ==========================================

        Const connectionString As String =
            "Server=localhost;Database=HfiBankingLab;" &
            "Integrated Security=True;Encrypt=True;" &
            "TrustServerCertificate=True;"

        Dim asOfDate As New DateTime(2026, 12, 27)

        Dim useApi As Boolean =
            args.Any(Function(arg) arg.Equals(
                "--api", StringComparison.OrdinalIgnoreCase))

        Dim integrationMethod As String =
            If(useApi, "REST API", "Selenium")

        Dim automationName As String =
            If(useApi,
               "CreditReviewAutomation.Api",
               "CreditReviewAutomation.Selenium")

        Dim repository As New AutomationRepository(connectionString)
        Dim evaluator As New CreditReviewEvaluator()

        Dim allExceptions As New List(Of ReviewException)
        Dim technicalErrors As New List(Of String)

        Dim successfulCount As Integer = 0
        Dim failedCount As Integer = 0
        Dim insertedCount As Integer = 0
        Dim attemptedCount As Integer = 0
        Dim runId As Long = 0

        Dim timer As Stopwatch = Stopwatch.StartNew()

        Console.WriteLine("HFI Banking Lab")
        Console.WriteLine("Starting credit review automation...")
        Console.WriteLine($"Integration method: {integrationMethod}")
        Console.WriteLine($"Simulation date: {asOfDate:yyyy-MM-dd}")

        Try

            runId = repository.StartRun(automationName)

            Console.WriteLine($"Automation Run ID: {runId}")

            Dim processReviews As Action(Of ICreditReviewSource) =
                Sub(source)

                    Dim reviewUrls = source.GetOverdueReviewUrls()

                    Console.WriteLine(
                        $"Reviews selected: {reviewUrls.Count}")

                    For Each reviewUrl In reviewUrls

                        attemptedCount += 1

                        Try

                            Dim review =
                                source.GetCreditReview(reviewUrl)

                            Dim exceptions =
                                evaluator.Evaluate(review, asOfDate)

                            allExceptions.AddRange(exceptions)

                            successfulCount += 1

                            Console.WriteLine(
                                $"[{attemptedCount}/{reviewUrls.Count}] " &
                                $"Review {review.ReviewId} | " &
                                $"{review.CompanyName} | " &
                                $"{exceptions.Count} exception(s)"
                            )

                        Catch ex As Exception

                            failedCount += 1

                            Dim errorDetail =
                                $"Review URL: {reviewUrl} | {ex.Message}"

                            technicalErrors.Add(errorDetail)

                            Console.WriteLine($"ERROR: {errorDetail}")

                        End Try

                    Next

                End Sub

            ' Select the integration method.

            If useApi Then

                Using api As New ApiClient(baseUrl)

                    processReviews(api)

                End Using

            Else

                Using driver As New ChromeDriver()

                    driver.Manage().Window.Maximize()

                    Dim portal As New PortalClient(driver, baseUrl)

                    processReviews(portal)

                End Using

            End If

            ' Persist detected exceptions.

            Console.WriteLine()
            Console.WriteLine("Saving exceptions to SQL Server...")

            insertedCount = repository.SaveExceptions(
                runId, allExceptions
            )

            ' Determine execution status.

            Dim runStatus As String =
                If(failedCount = 0, "Succeeded", "Failed")

            Dim errorMessage As String =
                If(technicalErrors.Count = 0,
                   Nothing,
                   String.Join(Environment.NewLine, technicalErrors))

            repository.CompleteRun(
                runId,
                runStatus,
                successfulCount,
                errorMessage
            )

            If failedCount > 0 Then
                Environment.ExitCode = 1
            End If

            timer.Stop()

            ' Display consolidated execution summary.

            Console.WriteLine()
            Console.WriteLine("========================================")
            Console.WriteLine("AUTOMATION RUN SUMMARY")
            Console.WriteLine("========================================")
            Console.WriteLine($"Run ID: {runId}")
            Console.WriteLine($"Integration method: {integrationMethod}")
            Console.WriteLine($"Status: {runStatus}")
            Console.WriteLine(
                $"Execution time: {timer.Elapsed.TotalSeconds:F2} seconds")
            Console.WriteLine($"Reviews attempted: {attemptedCount}")
            Console.WriteLine($"Successfully processed: {successfulCount}")
            Console.WriteLine($"Technical failures: {failedCount}")
            Console.WriteLine($"Business exceptions: {allExceptions.Count}")
            Console.WriteLine($"New exceptions inserted: {insertedCount}")
            Console.WriteLine(
                $"Existing exceptions skipped: " &
                $"{allExceptions.Count - insertedCount}"
            )

            Console.WriteLine()

            Dim exceptionGroups = allExceptions.
                GroupBy(Function(e) e.ExceptionType).
                OrderByDescending(Function(g) g.Count())

            For Each group In exceptionGroups

                Console.WriteLine($"{group.Key}: {group.Count()}")

            Next

            Console.WriteLine("========================================")

        Catch ex As Exception

            timer.Stop()

            Environment.ExitCode = 1

            Console.WriteLine($"FATAL ERROR: {ex.Message}")

            Console.WriteLine(
                $"Execution time: {timer.Elapsed.TotalSeconds:F2} seconds")

            If runId > 0 Then

                Try

                    repository.CompleteRun(
                        runId,
                        "Failed",
                        successfulCount,
                        ex.ToString()
                    )

                Catch auditException As Exception

                    Console.WriteLine(
                        $"Unable to update audit record: " &
                        auditException.Message
                    )

                End Try

            End If

        End Try

    End Sub

End Module
