Imports System
Imports System.Collections.Generic
Imports System.Globalization
Imports OpenQA.Selenium
Imports OpenQA.Selenium.Support.UI

Public Class PortalClient

    Private ReadOnly _driver As IWebDriver
    Private ReadOnly _wait As WebDriverWait
    Private ReadOnly _baseUrl As String

    Public Sub New(driver As IWebDriver, baseUrl As String)

        _driver = driver
        _baseUrl = baseUrl.TrimEnd("/"c)

        _wait = New WebDriverWait(
            _driver, TimeSpan.FromSeconds(10)
        )

    End Sub

    Public Function GetOverdueReviewUrls() As List(Of String)

        _driver.Navigate().GoToUrl(_baseUrl)

        Dim reviewsLink = _wait.Until(
            Function(d) d.FindElement(
                By.Id("nav-credit-reviews")
            )
        )

        reviewsLink.Click()

        Dim reviewCount = _wait.Until(
            Function(d) d.FindElement(By.Id("review-count"))
        )

        Console.WriteLine($"Credit reviews found: {reviewCount.Text}")

        Dim statusDropdown As New SelectElement(
            _driver.FindElement(By.Id("review-status"))
        )

        statusDropdown.SelectByValue("Overdue")

        Dim previousCount = _driver.FindElement(
            By.Id("review-count")
        )

        _driver.FindElement(
            By.Id("review-filter-button")
        ).Click()

        ' Wait for the filtered page to replace the original

        _wait.Until(
            Function(d)
                Try
                    Dim oldText = previousCount.Text
                    Return False
                Catch ex As StaleElementReferenceException
                    Return True
                End Try
            End Function
        )

        Dim overdueCount = _wait.Until(
            Function(d) d.FindElement(By.Id("review-count"))
        )

        Console.WriteLine($"Overdue credit reviews: {overdueCount.Text}")

        Dim reviewLinks = _driver.FindElements(
            By.CssSelector("a.review-detail-link")
        )

        Dim reviewUrls As New List(Of String)

        For Each link In reviewLinks
            reviewUrls.Add(link.GetAttribute("href"))
        Next

        Return reviewUrls

    End Function

    Public Function GetCreditReview(
        reviewUrl As String
    ) As CreditReview

        _driver.Navigate().GoToUrl(reviewUrl)

        _wait.Until(
            Function(d) d.FindElement(By.Id("company-name"))
        )

        ' Populate the credit review data model

        Dim review As New CreditReview With {
            .ReviewId = Integer.Parse(ReadText("review-id")),
            .CustomerNumber = ReadText("customer-number"),
            .CompanyName = ReadText("company-name"),
            .FacilityNumber = ReadText("facility-number"),
            .CreditLimit = ParseCurrency(ReadText("credit-limit")),
            .OutstandingBalance = ParseCurrency(ReadText("outstanding-balance")),
            .MinimumDscr = Decimal.Parse(
                ReadText("minimum-dscr"),
                CultureInfo.InvariantCulture
            ),
            .MaturityDate = ParseDate(ReadText("maturity-date")),
            .DueDate = ParseDate(ReadText("review-due-date")),
            .Status = ReadText("review-status")
        }

        ' Retrieve financial statements

        Dim financialRows = _driver.FindElements(
            By.CssSelector("#financial-statements-table tbody tr")
        )

        review.HasFinancialStatements = financialRows.Count > 0

        If review.HasFinancialStatements Then

            Dim latestStatement = financialRows(0)

            review.AnnualCashFlow = ParseNullableDecimal(
                latestStatement.FindElement(
                    By.ClassName("annual-cash-flow")
                ).Text
            )

            review.AnnualDebtService = ParseNullableDecimal(
                latestStatement.FindElement(
                    By.ClassName("annual-debt-service")
                ).Text
            )

        End If

        Return review

    End Function

    ' Helper methods

    Private Function ReadText(elementId As String) As String

        Return _driver.FindElement(By.Id(elementId)).Text

    End Function

    Private Function ParseCurrency(value As String) As Decimal

        Return Decimal.Parse(
            value.Replace("$", ""),
            CultureInfo.InvariantCulture
        )

    End Function

    Private Function ParseDate(value As String) As DateTime

        Return DateTime.ParseExact(
            value,
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture
        )

    End Function

    Private Function ParseNullableDecimal(
        value As String
    ) As Decimal?

        Dim result As Decimal

        If Decimal.TryParse(
            value,
            NumberStyles.Number,
            CultureInfo.InvariantCulture,
            result
        ) Then

            Return result

        End If

        Return Nothing

    End Function

End Class