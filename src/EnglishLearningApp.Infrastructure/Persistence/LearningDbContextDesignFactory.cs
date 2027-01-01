using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace EnglishLearningApp.Infrastructure.Persistence;

/// <summary>Used only by "dotnet ef". It uses a database in memory, so the tool cannot change user data.</summary>
internal sealed class LearningDbContextDesignFactory : IDesignTimeDbContextFactory<LearningDbContext>
{
    public LearningDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<LearningDbContext>().UseSqlite("Data Source=:memory:").Options);
}
