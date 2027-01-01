using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace EnglishLearningApp.Infrastructure.Persistence;

internal sealed class LearningDbContext(DbContextOptions<LearningDbContext> options) : DbContext(options)
{
    /// <summary>The key of the tables that have only one row.</summary>
    public const int SingleRowId = 1;

    /// <summary>The value of a stored time that is out of range. An exception would stop the whole query.</summary>
    public static readonly DateTimeOffset UnreadableTime = DateTimeOffset.MinValue;

    public DbSet<UserSettingsEntity> UserSettings => Set<UserSettingsEntity>();
    public DbSet<LearningProfileEntity> LearningProfiles => Set<LearningProfileEntity>();
    public DbSet<ExerciseEntity> Exercises => Set<ExerciseEntity>();
    public DbSet<ExerciseAttemptEntity> Attempts => Set<ExerciseAttemptEntity>();
    public DbSet<WordListEntity> WordLists => Set<WordListEntity>();
    public DbSet<MemorizationProgressEntity> MemorizationProgress => Set<MemorizationProgressEntity>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        // SQLite cannot order or compare DateTimeOffset. UTC ticks are a number, so it can.
        configurationBuilder.Properties<DateTimeOffset>().HaveConversion<UtcTicksConverter>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<UserSettingsEntity>(entity => ConfigureSingleRow(entity, "UserSettings"));
        modelBuilder.Entity<LearningProfileEntity>(entity => ConfigureSingleRow(entity, "LearningProfile"));

        modelBuilder.Entity<ExerciseEntity>(entity =>
        {
            entity.ToTable("Exercises");
            entity.Property(exercise => exercise.Id).ValueGeneratedNever();
        });

        modelBuilder.Entity<ExerciseAttemptEntity>(entity =>
        {
            entity.ToTable("ExerciseAttempts");
            entity.Property(attempt => attempt.Id).ValueGeneratedNever();
            entity.HasIndex(attempt => attempt.CompletedAt);
            entity.HasOne(attempt => attempt.Exercise)
                .WithMany()
                .HasForeignKey(attempt => attempt.ExerciseId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(attempt => attempt.Mistakes)
                .WithOne()
                .HasForeignKey(mistake => mistake.AttemptId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AttemptMistakeEntity>(entity =>
        {
            entity.ToTable("AttemptMistakes");
            entity.HasKey(mistake => new { mistake.AttemptId, mistake.Position });
            entity.Property(mistake => mistake.Position).ValueGeneratedNever();
        });

        modelBuilder.Entity<WordListEntity>(entity =>
        {
            entity.ToTable("WordLists");
            entity.Property(list => list.Id).ValueGeneratedNever();
            entity.HasMany(list => list.Items)
                .WithOne()
                .HasForeignKey(item => item.ListId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<WordListItemEntity>(entity =>
        {
            entity.ToTable("WordListItems");
            entity.HasKey(item => new { item.ListId, item.Position });
            entity.Property(item => item.Position).ValueGeneratedNever();
        });

        modelBuilder.Entity<MemorizationProgressEntity>(entity =>
        {
            entity.ToTable("MemorizationProgress");
            // The default collation of SQLite compares the keys exactly.
            entity.HasKey(progress => progress.Key);
        });
    }

    private static void ConfigureSingleRow<TEntity>(EntityTypeBuilder<TEntity> entity, string table)
        where TEntity : class
    {
        entity.ToTable(table, builder => builder.HasCheckConstraint($"CK_{table}_SingleRow", $"Id = {SingleRowId}"));
        entity.Property<int>("Id").ValueGeneratedNever();
    }

    private sealed class UtcTicksConverter() : ValueConverter<DateTimeOffset, long>(
        value => value.UtcTicks,
        ticks => ticks >= 0 && ticks <= DateTime.MaxValue.Ticks
            ? new DateTimeOffset(ticks, TimeSpan.Zero)
            : UnreadableTime);
}
