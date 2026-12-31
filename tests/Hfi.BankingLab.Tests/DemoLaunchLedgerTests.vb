Imports System
Imports Hfi.BankingLab.Portal.Services.Demo
Imports Microsoft.VisualStudio.TestTools.UnitTesting

<TestClass>
Public Class DemoLaunchLedgerTests

    Private Shared ReadOnly FixedTime As New DateTimeOffset(
        2026, 12, 30, 12, 0, 0, TimeSpan.Zero)

    <TestMethod>
    Public Sub NewLedger_ReservesExactlyOneStart()
        Dim id = Guid.NewGuid()
        Dim result = New DemoLaunchLedger().TryReserve(id, FixedTime, True)
        Assert.IsNotNull(result)
        Assert.AreEqual(1, result.DailyStarts)
        Assert.AreEqual(1, result.MonthlyStarts)
        Assert.AreEqual(id, result.ActiveRunId.Value)
    End Sub

    <TestMethod>
    Public Sub ActiveReservation_BlocksAnotherLaunch()
        Dim ledger = New DemoLaunchLedger().TryReserve(Guid.NewGuid(), FixedTime, True)
        Assert.IsNull(ledger.TryReserve(Guid.NewGuid(), FixedTime, False))
    End Sub

    <TestMethod>
    Public Sub TerminalExecution_AllowsNextReservation()
        Dim ledger = New DemoLaunchLedger().TryReserve(Guid.NewGuid(), FixedTime, True)
        Dim nextRun = ledger.TryReserve(Guid.NewGuid(), FixedTime, True)
        Assert.IsNotNull(nextRun)
        Assert.AreEqual(2, nextRun.DailyStarts)
        Assert.AreEqual(2, nextRun.MonthlyStarts)
    End Sub

    <TestMethod>
    Public Sub DailyLimit_RejectsEvenWhenPriorRunEnded()
        Dim ledger As New DemoLaunchLedger("2026-12-30", "2026-12", 20, 20)
        Assert.IsNull(ledger.TryReserve(Guid.NewGuid(), FixedTime, True))
    End Sub

    <TestMethod>
    Public Sub MonthlyLimit_RejectsEvenOnNewDay()
        Dim ledger As New DemoLaunchLedger("2026-12-29", "2026-12", 1, 300)
        Assert.IsNull(ledger.TryReserve(Guid.NewGuid(), FixedTime, True))
    End Sub

    <TestMethod>
    Public Sub NewUtcDay_ResetsDailyCountOnly()
        Dim ledger As New DemoLaunchLedger("2026-12-29", "2026-12", 20, 220)
        Dim result = ledger.TryReserve(Guid.NewGuid(), FixedTime, True)
        Assert.IsNotNull(result)
        Assert.AreEqual(1, result.DailyStarts)
        Assert.AreEqual(221, result.MonthlyStarts)
    End Sub

    <TestMethod>
    Public Sub NewMonth_ResetsBothCounts()
        Dim ledger As New DemoLaunchLedger("2026-11-30", "2026-11", 20, 300)
        Dim result = ledger.TryReserve(Guid.NewGuid(), FixedTime, True)
        Assert.IsNotNull(result)
        Assert.AreEqual(1, result.DailyStarts)
        Assert.AreEqual(1, result.MonthlyStarts)
    End Sub
End Class
