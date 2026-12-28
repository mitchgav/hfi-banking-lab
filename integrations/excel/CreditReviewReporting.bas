Attribute VB_Name = "CreditReviewReporting"
Option Explicit

Private Const CONNECTION_STRING As String = _
    "Provider=MSDASQL;" & _
    "Driver={ODBC Driver 18 for SQL Server};" & _
    "Server=localhost;" & _
    "Database=HfiBankingLab;" & _
    "Trusted_Connection=Yes;" & _
    "Encrypt=Yes;" & _
    "TrustServerCertificate=Yes;"

Public Sub RefreshReport()

    Dim conn As Object
    Dim wsDashboard As Worksheet
    Dim wsExceptions As Worksheet
    Dim wsRuns As Worksheet
    Dim previousScreenUpdating As Boolean
    Dim previousEvents As Boolean
    Dim errorMessage As String

    previousScreenUpdating = Application.ScreenUpdating
    previousEvents = Application.EnableEvents

    On Error GoTo ErrorHandler

    Application.ScreenUpdating = False
    Application.EnableEvents = False
    Application.StatusBar = "Connecting to SQL Server..."

    Set wsDashboard = ThisWorkbook.Worksheets("Dashboard")
    Set wsExceptions = ThisWorkbook.Worksheets("Exceptions")
    Set wsRuns = ThisWorkbook.Worksheets("Automation Runs")

    Set conn = CreateObject("ADODB.Connection")

    conn.ConnectionTimeout = 15
    conn.CommandTimeout = 30
    conn.Open CONNECTION_STRING

    Application.StatusBar = "Loading open exceptions..."

    LoadQuery conn, wsExceptions, _
        "SELECT * FROM dbo.vw_OpenReviewExceptions " & _
        "ORDER BY CompanyName, ReviewId, ExceptionType;", _
        "tblExceptions"

    Application.StatusBar = "Loading automation history..."

    LoadQuery conn, wsRuns, _
        "SELECT * FROM dbo.vw_AutomationRunHistory " & _
        "ORDER BY StartedAt DESC;", _
        "tblAutomationRuns"

    Application.StatusBar = "Building dashboard..."

    BuildDashboard conn, wsDashboard

    FormatReports wsExceptions, wsRuns

    wsDashboard.Activate

    MsgBox "Report refreshed successfully.", _
        vbInformation, "HFI Banking Lab"

CleanUp:

    On Error Resume Next

    If Not conn Is Nothing Then
        If conn.State = 1 Then conn.Close
    End If

    Set conn = Nothing

    Application.ScreenUpdating = previousScreenUpdating
    Application.EnableEvents = previousEvents
    Application.StatusBar = False

    Exit Sub

ErrorHandler:

    errorMessage = Err.Description

    MsgBox "Report refresh failed:" & vbCrLf & _
        errorMessage, vbCritical, "HFI Banking Lab"

    Resume CleanUp

End Sub

Private Sub LoadQuery( _
    ByVal conn As Object, _
    ByVal ws As Worksheet, _
    ByVal sql As String, _
    ByVal tableName As String)

    Dim rs As Object
    Dim i As Long
    Dim lastRow As Long
    Dim lastColumn As Long
    Dim tbl As ListObject

    Set rs = conn.Execute(sql)

    Do While ws.ListObjects.Count > 0
        ws.ListObjects(1).Unlist
    Loop

    ws.Cells.Clear

    For i = 0 To rs.Fields.Count - 1
        ws.Cells(1, i + 1).Value = rs.Fields(i).Name
    Next i

    lastColumn = rs.Fields.Count

    If Not rs.EOF Then
        ws.Range("A2").CopyFromRecordset rs
    End If

    rs.Close
    Set rs = Nothing

    lastRow = ws.Cells(ws.Rows.Count, 1).End(xlUp).Row

    If lastRow < 2 Then lastRow = 2

    Set tbl = ws.ListObjects.Add( _
        xlSrcRange, _
        ws.Range(ws.Cells(1, 1), _
        ws.Cells(lastRow, lastColumn)), _
        , xlYes)

    tbl.Name = tableName
    tbl.TableStyle = "TableStyleMedium2"

    ws.UsedRange.Columns.AutoFit

End Sub

Private Sub BuildDashboard( _
    ByVal conn As Object, _
    ByVal ws As Worksheet)

    Dim rs As Object
    Dim rowNumber As Long
    Dim totalExceptions As Long
    Dim overdueReviews As Long
    Dim dscrBreaches As Long
    Dim exceptionType As String
    Dim exceptionCount As Long
    Dim btn As Shape

    ws.Cells.UnMerge
    ws.Cells.Clear

    On Error Resume Next
    ws.Shapes("btnRefresh").Delete
    On Error GoTo 0

    ws.Columns("A:F").ColumnWidth = 20
    ws.Rows("1:20").RowHeight = 23

    With ws.Range("A1:F2")
        .Merge
        .Value = "HFI | Commercial Banking"
        .Interior.Color = RGB(20, 43, 67)
        .Font.Color = vbWhite
        .Font.Size = 22
        .Font.Bold = True
        .VerticalAlignment = xlCenter
    End With

    With ws.Range("A3:F3")
        .Merge
        .Value = "Credit Review Exception Report"
        .Font.Size = 14
        .Font.Bold = True
    End With

    ws.Range("A4:F4").Merge
    ws.Range("A4").Value = _
        "Last refreshed: " & Format(Now, "yyyy-mm-dd hh:mm:ss")

    ws.Range("A9").Value = "Exception Type"
    ws.Range("B9").Value = "Count"

    Set rs = conn.Execute( _
        "SELECT ExceptionType, ExceptionCount " & _
        "FROM dbo.vw_ExceptionSummary " & _
        "ORDER BY ExceptionCount DESC;")

    rowNumber = 10

    Do While Not rs.EOF

        exceptionType = CStr(rs.Fields("ExceptionType").Value)
        exceptionCount = CLng(rs.Fields("ExceptionCount").Value)

        ws.Cells(rowNumber, 1).Value = exceptionType
        ws.Cells(rowNumber, 2).Value = exceptionCount

        totalExceptions = totalExceptions + exceptionCount

        Select Case exceptionType

            Case "ReviewOverdue"
                overdueReviews = exceptionCount

            Case "DscrCovenantBreach"
                dscrBreaches = exceptionCount

        End Select

        rowNumber = rowNumber + 1

        rs.MoveNext

    Loop

    rs.Close
    Set rs = Nothing

    CreateMetric ws, "A6:B6", "A7:B7", _
        "Open Exceptions", totalExceptions

    CreateMetric ws, "C6:D6", "C7:D7", _
        "Overdue Reviews", overdueReviews

    CreateMetric ws, "E6:F6", "E7:F7", _
        "DSCR Breaches", dscrBreaches

    With ws.Range("A9:B9")
        .Interior.Color = RGB(20, 43, 67)
        .Font.Color = vbWhite
        .Font.Bold = True
    End With

    ws.Cells(rowNumber, 1).Value = "Total"
    ws.Cells(rowNumber, 2).Value = totalExceptions

    ws.Range(ws.Cells(rowNumber, 1), _
        ws.Cells(rowNumber, 2)).Font.Bold = True

    ws.Columns("A").ColumnWidth = 32
    ws.Columns("B").ColumnWidth = 14

    Set btn = ws.Shapes.AddShape( _
        msoShapeRoundedRectangle, _
        ws.Range("D10").Left, _
        ws.Range("D10").Top, _
        220, 36)

    With btn
        .Name = "btnRefresh"
        .TextFrame.Characters.Text = "Refresh from SQL Server"
        .Fill.ForeColor.RGB = RGB(0, 128, 128)
        .Line.Visible = msoFalse
        .TextFrame.Characters.Font.Color = vbWhite
        .TextFrame.Characters.Font.Bold = True
        .OnAction = "RefreshReport"
    End With

    ws.Range("A19:F19").Merge
    ws.Range("A19").Value = _
        "HFI Banking Lab | Synthetic demonstration data"

    ws.Range("A19").Font.Italic = True
    ws.Range("A19").Font.Color = RGB(100, 116, 139)

End Sub

Private Sub CreateMetric( _
    ByVal ws As Worksheet, _
    ByVal labelRange As String, _
    ByVal valueRange As String, _
    ByVal metricLabel As String, _
    ByVal metricValue As Long)

    With ws.Range(labelRange)
        .Merge
        .Value = metricLabel
        .Interior.Color = RGB(20, 43, 67)
        .Font.Color = vbWhite
        .Font.Bold = True
        .HorizontalAlignment = xlCenter
    End With

    With ws.Range(valueRange)
        .Merge
        .Value = metricValue
        .Interior.Color = RGB(224, 242, 241)
        .Font.Color = RGB(20, 43, 67)
        .Font.Size = 24
        .Font.Bold = True
        .HorizontalAlignment = xlCenter
        .VerticalAlignment = xlCenter
        .RowHeight = 38
        .NumberFormat = "#,##0"
    End With

End Sub

Private Sub FormatReports( _
    ByVal wsExceptions As Worksheet, _
    ByVal wsRuns As Worksheet)

    With wsExceptions
        .Columns("I:J").NumberFormat = "$#,##0.00"
        .Columns("K").NumberFormat = "yyyy-mm-dd"
        .Columns("N").NumberFormat = "yyyy-mm-dd hh:mm:ss"
        .Columns("M").ColumnWidth = 65
        .Columns("M").WrapText = True
        .UsedRange.Rows.AutoFit
    End With

    With wsRuns
        .Columns("C:D").NumberFormat = "yyyy-mm-dd hh:mm:ss"
        .Columns("G").NumberFormat = "0.00"
        .Columns("H").ColumnWidth = 50
        .Columns("H").WrapText = True
        .UsedRange.Rows.AutoFit
    End With

End Sub

