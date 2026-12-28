Imports System.Collections.Generic

Public Interface ICreditReviewSource

    Function GetOverdueReviewUrls() As List(Of String)

    Function GetCreditReview(
        reviewUrl As String) As CreditReview

End Interface