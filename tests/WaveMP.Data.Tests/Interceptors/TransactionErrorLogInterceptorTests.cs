using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using Npgsql;
using WaveMP.Data.Extensions;
using WaveMP.Data.Interceptors;
using WaveMP.Testing.Databases;
using WaveMP.Testing.Logs;

namespace WaveMP.Data.Tests.Interceptors;

/// <summary>
/// A transaction operation that the caller cancels, e.g. because the client closed its request, is not an error of the
/// server; any other failure of a transaction still is.
/// </summary>
[TestFixture]
[Category("Integration")]
public class TransactionErrorLogInterceptorTests
{
    private const string DatabaseName = "wavemp_tests_data_transaction_error_log";
    private const string TransactionCategory = "Microsoft.EntityFrameworkCore.Database.Transaction";

    private ErrorLogCollector _errorLog = null!;
    private LogMessageCollector _log = null!;
    private ILoggerFactory _loggerFactory = null!;

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        TestDatabaseSettings.CreateEmptyDatabase(DatabaseName);
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        TestDatabaseSettings.DropDatabase(DatabaseName);
    }

    [SetUp]
    public void SetUp()
    {
        _errorLog = new ErrorLogCollector();
        _log = new LogMessageCollector();
        _loggerFactory = LoggerFactory.Create(logging => logging
            .AddProvider(_errorLog)
            .AddProvider(_log)
            .SetMinimumLevel(LogLevel.Trace));
    }

    [TearDown]
    public void TearDown()
    {
        _loggerFactory.Dispose();
        _errorLog.Dispose();
        _log.Dispose();
    }

    [Test]
    public async Task CommitAsync_CanceledByTheCaller_IsLoggedAtDebugInsteadOfAsError()
    {
        await using WaveMpDbContext dbContext = CreateDbContext(withInterceptor: true);
        await using IDbContextTransaction transaction = await dbContext.Database.BeginTransactionAsync();
        using CancellationTokenSource canceled = new();
        await canceled.CancelAsync();

        Func<Task> commit = () => transaction.CommitAsync(canceled.Token);

        await commit.Should().ThrowAsync<OperationCanceledException>();
        _errorLog.Errors.Should().BeEmpty();
        _log.Entries.Should().Contain(
            $"Debug {TransactionCategory}: The transaction operation Commit was canceled. ");
    }

    [Test]
    public async Task SaveChangesAsync_InATransactionCanceledByTheCaller_IsNotLoggedAsError()
    {
        await using WaveMpDbContext dbContext = CreateDbContext(withInterceptor: true);
        await using IDbContextTransaction transaction = await dbContext.Database.BeginTransactionAsync();
        using CancellationTokenSource canceled = new();
        await canceled.CancelAsync();
        // Any change, so SaveChanges creates its savepoint in the transaction.
        dbContext.Add(new Entities.ServerSetting { Key = "aborted", Value = "{}", UpdatedAt = DateTimeOffset.UtcNow });

        Func<Task> save = () => dbContext.SaveChangesAsync(canceled.Token);

        await save.Should().ThrowAsync<OperationCanceledException>();
        _errorLog.Errors.Should().BeEmpty();
    }

    [Test]
    public async Task RollbackToSavepointAsync_OfAMissingSavepoint_IsStillLoggedAsError()
    {
        await using WaveMpDbContext dbContext = CreateDbContext(withInterceptor: true);
        await using IDbContextTransaction transaction = await dbContext.Database.BeginTransactionAsync();

        Func<Task> rollback = () => transaction.RollbackToSavepointAsync("missing");

        await rollback.Should().ThrowAsync<PostgresException>();
        _errorLog.Errors.Should().ContainSingle()
            .Which.Should().Be($"{TransactionCategory}: An error occurred using a transaction.");
    }

    [Test]
    public async Task CommitAsync_CanceledByTheCallerWithoutTheInterceptor_IsLoggedAsErrorByEfCore()
    {
        // The reason for the interceptor: once EF Core no longer logs a canceled operation as an error, it can go.
        await using WaveMpDbContext dbContext = CreateDbContext(withInterceptor: false);
        await using IDbContextTransaction transaction = await dbContext.Database.BeginTransactionAsync();
        using CancellationTokenSource canceled = new();
        await canceled.CancelAsync();

        Func<Task> commit = () => transaction.CommitAsync(canceled.Token);

        await commit.Should().ThrowAsync<OperationCanceledException>();
        _errorLog.Errors.Should().ContainSingle().Which.Should().StartWith(TransactionCategory);
    }

    private WaveMpDbContext CreateDbContext(bool withInterceptor)
    {
        DbContextOptionsBuilder<WaveMpDbContext> builder = new();
        builder
            .UseWaveMpNpgsql(TestDatabaseSettings.BuildConnectionString(DatabaseName))
            .UseLoggerFactory(_loggerFactory);
        if (withInterceptor)
        {
            builder.UseTransactionErrorLog(new TransactionErrorLogInterceptor(_loggerFactory));
        }

        return new WaveMpDbContext(builder.Options);
    }
}
