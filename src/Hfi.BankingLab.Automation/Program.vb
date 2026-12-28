Imports System
Imports System.Collections.Generic
Imports System.Linq
Imports OpenQA.Selenium.Chrome

Module Program

    Sub Main(args As String())

        Const baseUrl As String = "http://localhost:5253"

        Const connectionString As String =
            "Server=localhost;Database=HfiBankingLab;" &
            "Integrated Security=True;Encrypt=True;" &
            "TrustServerCertificate=True;"

        Dim asOfDate As New DateTime(2026, 12, 27)

        Dim repository As New AutomationRepository(connectionString)
        Dim evaluator As New CreditReviewEvaluator()

        Dim allExceptions As New List(Of ReviewException)
        Dim technicalErrors As New List(Of String)

        Dim successfulCount As Integer = 0
        Dim failedCount As Integer = 0
        Dim insertedCount As Integer = 0
        Dim attemptedCount As Integer = 0
        Dim runId As Long = 0

        Console.WriteLine("HFI Banking Lab")
        Console.WriteLine("Starting credit review automation...")
        Console.WriteLine($"Simulation date: {asOfDate:yyyy-MM-dd}")

        Try

            ' Create the execution audit record

            runId = repository.StartRun("CreditReviewAutomation")

            Console.WriteLine($"Automation Run ID: {runId}")

            Using driver As New ChromeDriver()

                driver.Manage().Window.Maximize()

                Dim portal As New PortalClient(driver, baseUrl)
                Dim reviewUrls = portal.GetOverdueReviewUrls()

                Console.WriteLine($"Reviews selected: {reviewUrls.Count}")

                For Each reviewUrl In reviewUrls

                    attemptedCount += 1

                    Try

                        Dim review = portal.GetCreditReview(reviewUrl)

                        Dim exceptions = evaluator.Evaluate(
                            review, asOfDate
                        )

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

            End Using

            ' Persist detected exceptions

            Console.WriteLine()
            Console.WriteLine("Saving exceptions to SQL Server...")

            insertedCount = repository.SaveExceptions(
                runId, allExceptions
            )

            ' Determine the overall execution status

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

            ' Display consolidated execution summary

            Console.WriteLine()
            Console.WriteLine("========================================")
            Console.WriteLine("AUTOMATION RUN SUMMARY")
            Console.WriteLine("========================================")
            Console.WriteLine($"Run ID: {runId}")
            Console.WriteLine($"Status: {runStatus}")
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

            Environment.ExitCode = 1

            Console.WriteLine($"FATAL ERROR: {ex.Message}")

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