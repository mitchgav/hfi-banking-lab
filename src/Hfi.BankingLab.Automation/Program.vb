Imports System

Module Program

    Sub Main(args As String())

        Dim customerName As String = "Maple Industrial Supply"
        Dim annualCashFlow As Decimal = 850000D
        Dim annualDebtService As Decimal = 720000D
        Dim minimumDscr As Decimal = 1.25D

        Dim dscr As Decimal? =
            CalculateDscr(annualCashFlow, annualDebtService)

        Console.WriteLine($"Customer: {customerName}")

        If dscr.HasValue Then

            Dim covenantBreached As Boolean =
                dscr.Value < minimumDscr

            Console.WriteLine($"DSCR: {dscr.Value:F2}")
            Console.WriteLine($"Covenant breached: {covenantBreached}")

        Else

            Console.WriteLine("DSCR: Unavailable")
            Console.WriteLine("Status: Manual review required")

        End If

    End Sub

    Function CalculateDscr(
        cashFlow As Decimal,
        debtService As Decimal
    ) As Decimal?

        If debtService <= 0D Then
            Return Nothing
        End If

        Return cashFlow / debtService

    End Function

End Module