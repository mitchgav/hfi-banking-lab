Imports System

Public Class CreditReview

    Public Property ReviewId As Integer
    Public Property CustomerNumber As String
    Public Property CompanyName As String
    Public Property FacilityNumber As String

    Public Property CreditLimit As Decimal
    Public Property OutstandingBalance As Decimal
    Public Property MinimumDscr As Decimal

    Public Property MaturityDate As DateTime
    Public Property DueDate As DateTime
    Public Property Status As String

    Public Property HasFinancialStatements As Boolean
    Public Property AnnualCashFlow As Decimal?
    Public Property AnnualDebtService As Decimal?

End Class