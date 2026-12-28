Imports System
Imports System.Collections.Generic
Imports System.Globalization
Imports System.Linq
Imports OpenQA.Selenium
Imports OpenQA.Selenium.Support.UI

Public Class PortalClient
    Implements ICreditReviewSource

    Private ReadOnly _driver As IWebDriver
    Private ReadOnly _wait As WebDriverWait
    Private ReadOnly _baseUrl As String

    Public Sub New(driver As IWebDriver, baseUrl As String)

        _driver = driver
        _baseUrl = baseUrl.TrimEnd("/"c)

        _wait = New WebDriverWait(
            _driver, TimeSpan.FromSeconds(10))

    End Sub

    Public Function GetOverdueReviewUrls() As List(Of String) _
        Implements ICreditReviewSource.GetOverdueReviewUrls

        _driver.Navigate().GoToUrl(_baseUrl)

        _wait.Until(
            Function(d) d.FindElement(
                By.Id("nav-credit-reviews"))
        ).Click()

        Dim previousCount = _wait.Until(
            Function(d) d.FindElement(
                By.Id("review-count"))
        )

        Dim statusFilter As New SelectElement(
            _driver.FindElement(By.Id("review-status"))
        )

        statusFilter.SelectByValue("Overdue")

        _driver.FindElement(
            By.Id("review-filter-button")
        ).Click()

        _wait.Until(
            Function(d)

                Try
                    Dim displayed = previousCount.Displayed
                    Return False

                Catch ex As StaleElementReferenceException
                    Return True

                End Try

            End Function
        )

        Dim reviewCount = _wait.Until(
            Function(d) d.FindElement(
                By.Id("review-count"))
        )

        Dim reviewUrls = _driver.FindElements(
            By.CssSelector("a.review-detail-link")
        ).Select(
            Function(element) element.GetAttribute("href")
        ).ToList()

        Console.WriteLine(reviewCount.Text)
        Console.WriteLine(
            $"Review links collected: {reviewUrls.Count}")

        Return reviewUrls

    End Function

    Public Function GetCreditReview(
        reviewUrl As String) As CreditReview _
        Implements ICreditReviewSource.GetCreditReview

        _driver.Navigate().GoToUrl(reviewUrl)

        _wait.Until(
            Function(d) d.FindElement(
                By.Id("company-name"))
        )

        Dim review As New CreditReview With {
            .ReviewId = Integer.Parse(ReadText("review-id")),
            .CustomerNumber = ReadText("customer-number"),
            .CompanyName = ReadText("company-name"),
            .FacilityNumber = ReadText("facility-number"),
            .CreditLimit = ParseCurrency(ReadText("credit-limit")),
            .OutstandingBalance = ParseCurrency(
                ReadText("outstanding-balance")),
            .MinimumDscr = Decimal.Parse(
                ReadText("minimum-dscr"),
                CultureInfo.InvariantCulture),
            .MaturityDate = ParseDate(ReadText("maturity-date")),
            .DueDate = ParseDate(ReadText("review-due-date")),
            .Status = ReadText("review-status")
        }

        Dim financialRows = _driver.FindElements(
            By.CssSelector(
                "#financial-statements-table tbody tr")
        )

        review.HasFinancialStatements =
            financialRows.Count > 0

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

    Private Function ReadText(id As String) As String

        Return _driver.FindElement(
            By.Id(id)
        ).Text.Trim()

    End Function

    Private Function ParseCurrency(value As String) As Decimal

        Return Decimal.Parse(
            value.Replace("$", "").Trim(),
            NumberStyles.Number,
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
        value As String) As Decimal?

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