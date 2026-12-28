Imports System
Imports System.Data
Imports System.Collections.Generic
Imports Microsoft.Data.SqlClient

Public Class AutomationRepository

    Private ReadOnly _connectionString As String

    Public Sub New(connectionString As String)

        _connectionString = connectionString

    End Sub

    Public Function StartRun(
        automationName As String
    ) As Long

        Const sql As String =
            "INSERT INTO dbo.AutomationRuns
                (AutomationName, Status)
             OUTPUT INSERTED.RunId
             VALUES
                (@AutomationName, 'Running');"

        Using connection As New SqlConnection(_connectionString)

            connection.Open()

            Using command As New SqlCommand(sql, connection)

                command.Parameters.Add(
                    "@AutomationName",
                    SqlDbType.VarChar, 100
                ).Value = automationName

                Return Convert.ToInt64(command.ExecuteScalar())

            End Using

        End Using

    End Function

    Public Sub CompleteRun(
        runId As Long,
        status As String,
        recordsProcessed As Integer,
        Optional errorMessage As String = Nothing
    )

        Const sql As String =
            "UPDATE dbo.AutomationRuns
             SET CompletedAt = SYSUTCDATETIME(),
                 Status = @Status,
                 RecordsProcessed = @RecordsProcessed,
                 ErrorMessage = @ErrorMessage
             WHERE RunId = @RunId;"

        Using connection As New SqlConnection(_connectionString)

            connection.Open()

            Using command As New SqlCommand(sql, connection)

                command.Parameters.Add(
                    "@RunId", SqlDbType.BigInt
                ).Value = runId

                command.Parameters.Add(
                    "@Status", SqlDbType.VarChar, 20
                ).Value = status

                command.Parameters.Add(
                    "@RecordsProcessed", SqlDbType.Int
                ).Value = recordsProcessed

                command.Parameters.Add(
                    "@ErrorMessage", SqlDbType.NVarChar, -1
                ).Value = If(
                    errorMessage Is Nothing,
                    CType(DBNull.Value, Object),
                    CType(errorMessage, Object)
                )

                command.ExecuteNonQuery()

            End Using

        End Using

    End Sub

Public Function SaveExceptions(
    runId As Long,
    exceptions As IEnumerable(Of ReviewException)
) As Integer

    Const sql As String =
        "INSERT INTO dbo.ReviewExceptions
            (ReviewId, RunId, ExceptionType, Description)
         SELECT
            @ReviewId, @RunId, @ExceptionType, @Description
         WHERE NOT EXISTS (
             SELECT 1
             FROM dbo.ReviewExceptions WITH (UPDLOCK, HOLDLOCK)
             WHERE ReviewId = @ReviewId
               AND ExceptionType = @ExceptionType
               AND ResolvedAt IS NULL
         );"

    Dim insertedCount As Integer = 0

    Using connection As New SqlConnection(_connectionString)

        connection.Open()

        Using transaction = connection.BeginTransaction()

            Try

                Using command As New SqlCommand(
                    sql, connection, transaction
                )

                    command.Parameters.Add(
                        "@RunId", SqlDbType.BigInt
                    ).Value = runId

                    command.Parameters.Add(
                        "@ReviewId", SqlDbType.Int
                    )

                    command.Parameters.Add(
                        "@ExceptionType", SqlDbType.VarChar, 50
                    )

                    command.Parameters.Add(
                        "@Description", SqlDbType.NVarChar, 1000
                    )

                    For Each issue In exceptions

                        command.Parameters("@ReviewId").Value =
                            issue.ReviewId

                        command.Parameters("@ExceptionType").Value =
                            issue.ExceptionType

                        command.Parameters("@Description").Value =
                            issue.Description

                        insertedCount += command.ExecuteNonQuery()

                    Next

                End Using

                transaction.Commit()

            Catch

                transaction.Rollback()
                Throw

            End Try

        End Using

    End Using

    Return insertedCount

End Function

End Class