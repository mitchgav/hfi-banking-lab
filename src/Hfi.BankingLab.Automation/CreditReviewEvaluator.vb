Imports System
Imports System.Collections.Generic

Public Class CreditReviewEvaluator

    Public Function Evaluate(
        review As CreditReview,
        asOfDate As DateTime
    ) As List(Of ReviewException)

        Dim exceptions As New List(Of ReviewException)

        ' Check credit limit

        If review.OutstandingBalance > review.CreditLimit Then

            exceptions.Add(New ReviewException With {
                .ReviewId = review.ReviewId,
                .ExceptionType = "CreditLimitExceeded",
                .Description = "Outstanding balance exceeds authorized credit limit."
            })

        End If

        ' Check facility maturity

        If review.MaturityDate.Date < asOfDate.Date Then

            exceptions.Add(New ReviewException With {
                .ReviewId = review.ReviewId,
                .ExceptionType = "FacilityExpired",
                .Description = "Credit facility maturity date has passed."
            })

        End If

        ' Check overdue credit review

        If review.DueDate.Date < asOfDate.Date AndAlso
           review.Status <> "Completed" Then

            Dim daysOverdue = (asOfDate.Date - review.DueDate.Date).Days

            exceptions.Add(New ReviewException With {
                .ReviewId = review.ReviewId,
                .ExceptionType = "ReviewOverdue",
                .Description = $"Credit review overdue by {daysOverdue} days."
            })

        End If

        ' Check financial statement availability

        If Not review.HasFinancialStatements Then

            exceptions.Add(New ReviewException With {
                .ReviewId = review.ReviewId,
                .ExceptionType = "MissingFinancialStatements",
                .Description = "No financial statements available."
            })

            Return exceptions

        End If

        ' Validate financial data

        If Not review.AnnualCashFlow.HasValue OrElse
           Not review.AnnualDebtService.HasValue OrElse
           review.AnnualDebtService.Value <= 0D Then

            exceptions.Add(New ReviewException With {
                .ReviewId = review.ReviewId,
                .ExceptionType = "InvalidFinancialData",
                .Description = "Financial information is incomplete or invalid."
            })

            Return exceptions

        End If

        ' Calculate and evaluate DSCR

        Dim dscr = CalculateDscr(
            review.AnnualCashFlow.Value,
            review.AnnualDebtService.Value
        )

        If dscr < review.MinimumDscr Then

            exceptions.Add(New ReviewException With {
                .ReviewId = review.ReviewId,
                .ExceptionType = "DscrCovenantBreach",
                .Description = $"DSCR of {dscr:F2} is below the required {review.MinimumDscr:F2}."
            })

        End If

        Return exceptions

    End Function

    Public Function CalculateDscr(
        cashFlow As Decimal,
        debtService As Decimal
    ) As Decimal

        If debtService <= 0D Then
            Throw New ArgumentOutOfRangeException(NameOf(debtService))
        End If

        Return cashFlow / debtService

    End Function

End Class