Imports System
Imports System.Linq
Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports Hfi.BankingLab.Automation

<TestClass>
Public Class CreditReviewEvaluatorTests

    Private ReadOnly _evaluator As New CreditReviewEvaluator()

    Private ReadOnly _asOfDate As New DateTime(2026, 12, 27)

    Private Function CreateValidReview() As CreditReview

        Return New CreditReview With {
            .ReviewId = 1,
            .CustomerNumber = "CUST-TEST",
            .CompanyName = "Test Manufacturing Inc.",
            .FacilityNumber = "FAC-TEST",
            .CreditLimit = 1000000D,
            .OutstandingBalance = 750000D,
            .MinimumDscr = 1.25D,
            .MaturityDate = _asOfDate.AddYears(2),
            .DueDate = _asOfDate.AddDays(30),
            .Status = "Pending",
            .HasFinancialStatements = True,
            .AnnualCashFlow = 300000D,
            .AnnualDebtService = 200000D
        }

    End Function

    <TestMethod>
    Public Sub ValidReview_ReturnsNoExceptions()

        Dim review = CreateValidReview()

        Dim result = _evaluator.Evaluate(review, _asOfDate)

        Assert.IsEmpty(result)

    End Sub

    <TestMethod>
    Public Sub OverdueReview_ReturnsOverdueException()

        Dim review = CreateValidReview()
        review.DueDate = _asOfDate.AddDays(-30)

        Dim result = _evaluator.Evaluate(review, _asOfDate)

        Assert.HasCount(1, result)
        Assert.AreEqual("ReviewOverdue", result(0).ExceptionType)

    End Sub

    <TestMethod>
    Public Sub CompletedReview_IsNotFlaggedAsOverdue()

        Dim review = CreateValidReview()
        review.DueDate = _asOfDate.AddDays(-30)
        review.Status = "Completed"

        Dim result = _evaluator.Evaluate(review, _asOfDate)

        Assert.IsEmpty(result)

    End Sub

    <TestMethod>
    Public Sub LowDscr_ReturnsCovenantBreach()

        Dim review = CreateValidReview()
        review.AnnualCashFlow = 200000D

        Dim result = _evaluator.Evaluate(review, _asOfDate)

        Assert.HasCount(1, result)
        Assert.AreEqual("DscrCovenantBreach", result(0).ExceptionType)

    End Sub

    <TestMethod>
    Public Sub DscrEqualToThreshold_IsAccepted()

        Dim review = CreateValidReview()
        review.AnnualCashFlow = 250000D

        Dim result = _evaluator.Evaluate(review, _asOfDate)

        Assert.IsEmpty(result)

    End Sub

    <TestMethod>
    Public Sub MissingStatements_ReturnsMissingFinancials()

        Dim review = CreateValidReview()
        review.HasFinancialStatements = False
        review.AnnualCashFlow = Nothing
        review.AnnualDebtService = Nothing

        Dim result = _evaluator.Evaluate(review, _asOfDate)

        Assert.HasCount(1, result)
        Assert.AreEqual(
            "MissingFinancialStatements",
            result(0).ExceptionType
        )

    End Sub

    <TestMethod>
    Public Sub MissingCashFlow_ReturnsInvalidFinancialData()

        Dim review = CreateValidReview()
        review.AnnualCashFlow = Nothing

        Dim result = _evaluator.Evaluate(review, _asOfDate)

        Assert.HasCount(1, result)
        Assert.AreEqual("InvalidFinancialData", result(0).ExceptionType)

    End Sub

    <TestMethod>
    Public Sub ZeroDebtService_ReturnsInvalidFinancialData()

        Dim review = CreateValidReview()
        review.AnnualDebtService = 0D

        Dim result = _evaluator.Evaluate(review, _asOfDate)

        Assert.HasCount(1, result)
        Assert.AreEqual("InvalidFinancialData", result(0).ExceptionType)

    End Sub

    <TestMethod>
    Public Sub NegativeDebtService_ReturnsInvalidFinancialData()

        Dim review = CreateValidReview()
        review.AnnualDebtService = -1000D

        Dim result = _evaluator.Evaluate(review, _asOfDate)

        Assert.HasCount(1, result)
        Assert.AreEqual("InvalidFinancialData", result(0).ExceptionType)

    End Sub

    <TestMethod>
    Public Sub ExcessBalance_ReturnsCreditLimitException()

        Dim review = CreateValidReview()
        review.OutstandingBalance = 1100000D

        Dim result = _evaluator.Evaluate(review, _asOfDate)

        Assert.HasCount(1, result)
        Assert.AreEqual("CreditLimitExceeded", result(0).ExceptionType)

    End Sub

    <TestMethod>
    Public Sub ExpiredFacility_ReturnsFacilityExpired()

        Dim review = CreateValidReview()
        review.MaturityDate = _asOfDate.AddDays(-1)

        Dim result = _evaluator.Evaluate(review, _asOfDate)

        Assert.HasCount(1, result)
        Assert.AreEqual("FacilityExpired", result(0).ExceptionType)

    End Sub

    <TestMethod>
    Public Sub MultipleProblems_ReturnMultipleExceptions()

        Dim review = CreateValidReview()

        review.DueDate = _asOfDate.AddDays(-30)
        review.OutstandingBalance = 1100000D
        review.MaturityDate = _asOfDate.AddDays(-1)
        review.AnnualCashFlow = 100000D

        Dim result = _evaluator.Evaluate(review, _asOfDate)

        Assert.HasCount(4, result)

        Assert.IsTrue(
            result.Any(Function(e) e.ExceptionType = "ReviewOverdue")
        )

        Assert.IsTrue(
            result.Any(Function(e) e.ExceptionType = "CreditLimitExceeded")
        )

        Assert.IsTrue(
            result.Any(Function(e) e.ExceptionType = "FacilityExpired")
        )

        Assert.IsTrue(
            result.Any(Function(e) e.ExceptionType = "DscrCovenantBreach")
        )

    End Sub

    <TestMethod>
    Public Sub CalculateDscr_ReturnsCorrectRatio()

        Dim result = _evaluator.CalculateDscr(300000D, 200000D)

        Assert.AreEqual(1.5D, result)

    End Sub

End Class