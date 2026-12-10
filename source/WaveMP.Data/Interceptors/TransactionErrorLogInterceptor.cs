using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;
using WaveMP.Data.Extensions;

namespace WaveMP.Data.Interceptors;

/// <summary>
/// Logs the failed operations of transactions (commit, rollback, savepoints) in place of EF Core, which logs
/// them as errors even when the caller canceled the operation, e.g. because the client closed its request, while it
/// already logs canceled commands and connections at the level Debug. A canceled operation is logged at the level
/// Debug, every other failure as an error, as before. The entries keep the category, the event and the message of EF
/// Core, so the log levels configured for EF Core still apply. Takes effect together with the log of EF Core switched
/// off for this event (<see cref="DbContextOptionsBuilderExtensions.UseTransactionErrorLog"/>).
/// </summary>
public sealed class TransactionErrorLogInterceptor(ILoggerFactory loggerFactory) : DbTransactionInterceptor
{
    private const string ErrorMessage = "An error occurred using a transaction.";

    private readonly ILogger _logger = loggerFactory.CreateLogger(DbLoggerCategory.Database.Transaction.Name);

    public override void TransactionFailed(DbTransaction transaction, TransactionErrorEventData eventData)
    {
        Log(eventData, CancellationToken.None);
    }

    public override Task TransactionFailedAsync(
        DbTransaction transaction,
        TransactionErrorEventData eventData,
        CancellationToken cancellationToken = default)
    {
        Log(eventData, cancellationToken);
        return Task.CompletedTask;
    }

    private void Log(TransactionErrorEventData eventData, CancellationToken cancellationToken)
    {
        if (eventData.Exception is OperationCanceledException && cancellationToken.IsCancellationRequested)
        {
            _logger.LogDebug(
                RelationalEventId.TransactionError,
                "The transaction operation {Action} was canceled.",
                eventData.Action);
            return;
        }

        _logger.LogError(RelationalEventId.TransactionError, eventData.Exception, ErrorMessage);
    }
}
