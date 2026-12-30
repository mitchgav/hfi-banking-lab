Imports OpenQA.Selenium
Imports OpenQA.Selenium.Support.UI

Namespace Demo

    ''' <summary>
    ''' Provides browser-based interactions with the simulated
    ''' legacy banking application.
    ''' </summary>
    Public Class DemoPortalClient

        Private ReadOnly _driver As IWebDriver
        Private ReadOnly _wait As WebDriverWait
        Private ReadOnly _baseUrl As String

        Public Sub New(driver As IWebDriver, baseUrl As String)

            _driver = driver
            _baseUrl = baseUrl.TrimEnd("/"c)

            _wait = New WebDriverWait(
                driver,
                TimeSpan.FromSeconds(10))

        End Sub

        ''' <summary>
        ''' Initializes an isolated demonstration through the
        ''' application's normal browser interface.
        ''' </summary>
        Public Function InitializeRun() As String

            _driver.Navigate().GoToUrl(
                $"{_baseUrl}/Demo")

            ClickElement(By.Id("start-demo-button"))

            _wait.Until(
                Function(d) d.FindElement(
                    By.Id("credit-reviews-table")))

            Return _driver.Url

        End Function

        ''' <summary>
        ''' Retrieves pending credit review URLs through the
        ''' legacy application's work queue.
        ''' </summary>
        Public Function GetPendingReviewUrls(
            queueUrl As String) As List(Of String)

            _driver.Navigate().GoToUrl(queueUrl)

            SelectDropdownValue(
                By.Id("review-status"), "Pending")

            Dim previousCount = _driver.FindElement(
                By.Id("review-count"))

            ClickElement(By.Id("review-filter-button"))

            WaitForPageReplacement(previousCount)

            _wait.Until(
                Function(d) d.FindElement(
                    By.Id("credit-reviews-table")))

            Return _driver.FindElements(
                By.CssSelector("a.review-detail-link")).
                Select(Function(element) element.GetAttribute("href")).
                ToList()

        End Function

        ''' <summary>
        ''' Enters calculated findings through the legacy
        ''' application's browser controls.
        ''' </summary>
        Public Sub PopulateReviewForm(
            recommendation As String,
            notes As String)

            Console.WriteLine("Selecting recommendation...")

            SelectDropdownValue(
                By.Id("recommendation"), recommendation)

            Console.WriteLine("Entering review notes...")

            Dim notesField = WaitForEnabledElement(
                By.Id("review-notes"))

            ScrollIntoView(notesField)

            notesField.Clear()
            notesField.SendKeys(notes)

        End Sub

        ''' <summary>
        ''' Submits the populated form and captures the
        ''' application's response.
        ''' </summary>
        Public Function SubmitReviewForm() As (
            Succeeded As Boolean,
            Message As String)

            Console.WriteLine("Submitting review findings...")

            Dim submitButton = WaitForEnabledElement(
                By.Id("submit-review-button"))

            ClickElement(By.Id("submit-review-button"))

            WaitForPageReplacement(submitButton)

            Dim result = _wait.Until(
                Function(d) d.FindElement(
                    By.Id("submission-result")))

            Dim succeeded = String.Equals(
                result.GetAttribute("data-success"),
                "true",
                StringComparison.OrdinalIgnoreCase)

            Return (succeeded, result.Text)

        End Function

        ''' <summary>
        ''' Reloads the record and verifies that the submitted
        ''' findings were actually recorded.
        ''' </summary>
        Public Function VerifySubmission(
            expectedRecommendation As String,
            expectedNotes As String) As Boolean

            Dim reviewUrl = _driver.Url

            ' Use GET rather than refreshing a POST response.
            _driver.Navigate().GoToUrl(reviewUrl)

            Dim status = _wait.Until(
                Function(d) d.FindElement(
                    By.Id("review-status"))).Text.Trim()

            If status <> "Submitted" Then
                Return False
            End If

            Dim savedRecommendation = _driver.FindElement(
                By.Id("saved-recommendation")).Text.Trim()

            Dim savedNotes = _driver.FindElement(
                By.Id("saved-notes")).GetDomProperty(
                    "textContent").Trim()

            Dim submittedAt = _driver.FindElement(
                By.Id("submitted-at")).Text.Trim()

            Return savedRecommendation = expectedRecommendation AndAlso
                   NormalizeNotes(savedNotes) =
                       NormalizeNotes(expectedNotes) AndAlso
                   Not String.IsNullOrWhiteSpace(submittedAt)

        End Function

        ' ==========================================
        ' Browser interaction reliability helpers
        ' ==========================================

        ''' <summary>
        ''' Waits for a visible, enabled browser control.
        ''' </summary>
        Private Function WaitForEnabledElement(
            locator As By) As IWebElement

            Return _wait.Until(
                Function(d) As IWebElement

                    Try

                        Dim element = d.FindElement(locator)

                        If element.Displayed AndAlso
                           element.Enabled Then

                            Return element

                        End If

                        Return Nothing

                    Catch ex As StaleElementReferenceException

                        Return Nothing

                    End Try

                End Function)

        End Function

        ''' <summary>
        ''' Positions an element away from common viewport
        ''' obstructions such as fixed headers and footers.
        ''' </summary>
        Private Sub ScrollIntoView(element As IWebElement)

            Dim js = DirectCast(_driver, IJavaScriptExecutor)

            js.ExecuteScript(
                "arguments[0].scrollIntoView(" &
                "{block: 'center', inline: 'nearest', " &
                "behavior: 'instant'});",
                element)

        End Sub

        ''' <summary>
        ''' Prefers native Selenium clicks and uses a logged
        ''' JavaScript fallback for intercepted interactions.
        ''' </summary>
        Private Sub ClickElement(locator As By)

            Dim element = WaitForEnabledElement(locator)

            Try

                element.Click()
                Return

            Catch ex As ElementClickInterceptedException

                Console.WriteLine(
                    $"Click intercepted: {locator}. Repositioning.")

            End Try

            element = WaitForEnabledElement(locator)

            ScrollIntoView(element)

            Try

                element.Click()
                Return

            Catch ex As ElementClickInterceptedException

                Console.WriteLine(
                    $"JavaScript click fallback: {locator}")

            End Try

            element = WaitForEnabledElement(locator)

            Dim js = DirectCast(_driver, IJavaScriptExecutor)

            ' Invoke the control's normal click handler without
            ' bypassing disabled controls or server validation.
            js.ExecuteScript(
                "if (!arguments[0].disabled && " &
                "!arguments[0].matches(':disabled') && " &
                "arguments[0].getAttribute('aria-disabled') !== 'true') {" &
                "arguments[0].click();" &
                "} else {" &
                "throw new Error('Control is disabled.');" &
                "}",
                element)

        End Sub

        ''' <summary>
        ''' Selects a dropdown value using Selenium, with a
        ''' controlled DOM fallback for intercepted clicks.
        ''' </summary>
        Private Sub SelectDropdownValue(
            locator As By,
            value As String)

            Dim element = WaitForEnabledElement(locator)

            Try

                Dim dropdown As New SelectElement(element)

                dropdown.SelectByValue(value)

                Return

            Catch ex As ElementClickInterceptedException

                Console.WriteLine(
                    $"Dropdown click intercepted: {locator}. Repositioning.")

            End Try

            element = WaitForEnabledElement(locator)

            ScrollIntoView(element)

            Try

                Dim dropdown As New SelectElement(element)

                dropdown.SelectByValue(value)

                Return

            Catch ex As ElementClickInterceptedException

                Console.WriteLine(
                    $"JavaScript dropdown fallback: {locator}")

            End Try

            element = WaitForEnabledElement(locator)

            Dim js = DirectCast(_driver, IJavaScriptExecutor)

            ' Validate the requested option and dispatch the
            ' events normally associated with a selection change.
            js.ExecuteScript(
                "const select = arguments[0];" &
                "const value = arguments[1];" &
                "const option = Array.from(select.options)" &
                ".find(o => o.value === value);" &
                "if (select.matches(':disabled') || " &
                "select.getAttribute('aria-disabled') === 'true' || " &
                "!option || option.matches(':disabled')) {" &
                "throw new Error('Selection is unavailable.');" &
                "}" &
                "select.value = value;" &
                "select.dispatchEvent(new Event('input', {bubbles: true}));" &
                "select.dispatchEvent(new Event('change', {bubbles: true}));",
                element,
                value)

            If element.GetDomProperty("value") <> value Then

                Throw New InvalidOperationException(
                    "Dropdown selection could not be verified.")

            End If

        End Sub

        ''' <summary>
        ''' Waits until the previous document has been replaced.
        ''' </summary>
        Private Sub WaitForPageReplacement(
            previousElement As IWebElement)

            _wait.Until(
                Function(d)
                    Try
                        Dim displayed = previousElement.Displayed
                        Return False
                    Catch ex As StaleElementReferenceException
                        Return True
                    End Try
                End Function)

        End Sub

        ' Browser form submissions may normalize line endings.
        Private Shared Function NormalizeNotes(
            value As String) As String

            Return value.
                Replace(vbCrLf, vbLf).
                Replace(vbCr, vbLf).
                Trim()

        End Function

    End Class

End Namespace
