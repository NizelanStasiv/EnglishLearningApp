using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;

namespace EnglishLearningApp.Infrastructure.Persistence;

/// <summary>
/// Used instead of AddDbContextFactory: with that registration EF Core resolves services from the application
/// provider on first use, and this fails while the provider closes and the last answer is still being saved.
/// </summary>
internal sealed class LearningDbContextFactory(LearningDatabaseOptions database, ILoggerFactory loggerFactory)
    : IDbContextFactory<LearningDbContext>
{
    private readonly DbContextOptions<LearningDbContext> _options = new DbContextOptionsBuilder<LearningDbContext>()
        .UseSqlite(new SqliteConnectionStringBuilder
        {
            DataSource = database.DatabasePath,
            ForeignKeys = true,
            // A pooled connection keeps the file open after the operation.
            Pooling = false
        }.ToString())
        .UseLoggerFactory(loggerFactory)
        // EF Core keeps one internal provider for each logger factory. The application has one, tests have many.
        .ConfigureWarnings(warnings => warnings.Ignore(CoreEventId.ManyServiceProvidersCreatedWarning))
        .Options;

    public LearningDbContext CreateDbContext() => new(_options);
}
