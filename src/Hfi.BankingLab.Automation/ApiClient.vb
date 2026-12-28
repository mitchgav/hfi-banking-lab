Imports System.Net.Http
Imports System.Net.Http.Json
Imports System.Collections.Generic
Imports System.Linq

Public Class ApiClient
    Implements IDisposable
    Implements ICreditReviewSource

    Private ReadOnly _httpClient As HttpClient

    Public Sub New(baseUrl As String)

        _httpClient = New HttpClient With {
            .BaseAddress = New Uri(baseUrl.TrimEnd("/"c) & "/"),
            .Timeout = TimeSpan.FromSeconds(30)
        }

    End Sub

    Public Function GetOverdueReviewUrls() As List(Of String) _
        Implements ICreditReviewSource.GetOverdueReviewUrls

        Dim reviewIds = _httpClient _
            .GetFromJsonAsync(Of List(Of Integer))(
                "api/credit-reviews") _
            .GetAwaiter().GetResult()

        If reviewIds Is Nothing Then
            Throw New InvalidOperationException(
                "The API returned an empty response.")
        End If

        Return reviewIds.Select(
            Function(id) $"api/credit-reviews/{id}"
        ).ToList()

    End Function

    Public Function GetCreditReview(
        reviewUrl As String) As CreditReview _
        Implements ICreditReviewSource.GetCreditReview

        Dim review = _httpClient _
            .GetFromJsonAsync(Of CreditReview)(reviewUrl) _
            .GetAwaiter().GetResult()

        If review Is Nothing Then
            Throw New InvalidOperationException(
                $"No credit review returned for {reviewUrl}.")
        End If

        Return review

    End Function

    Public Sub Dispose() Implements IDisposable.Dispose

        _httpClient.Dispose()

    End Sub

End Class