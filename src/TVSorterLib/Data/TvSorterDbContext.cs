using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TVSorter.Model;

namespace TVSorter.Data;

public class TvSorterDbContext : DbContext
{
    private readonly string _dbPath;

    private bool _isNew;

    public DbSet<TvShow> TvShows { get; set; }
    public DbSet<Episode> Episodes { get; set; }
    public DbSet<Setting> Settings { get; set; }

    public TvSorterDbContext()
    {
        // An older version kept the database next to the executable, take that one over if it is there.
        AppPaths.MigrateLegacyData();

        _dbPath = AppPaths.DatabaseFile;

        // Remembered now: opening a connection creates the file.
        _isNew = !File.Exists(_dbPath);
        if (_isNew)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_dbPath)!);
        }
    }

    /// <summary>
    ///     Creates the tables when the database file did not exist yet. To be awaited before the
    ///     context is queried.
    /// </summary>
    public async Task CreateIfNewAsync(CancellationToken cancellationToken = default)
    {
        if (!_isNew)
        {
            return;
        }

        await Database.MigrateAsync(cancellationToken);
        _isNew = false;
    }

    protected override void OnConfiguring(DbContextOptionsBuilder options)
        => options.UseSqlite($"Data Source={_dbPath}");

    protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.ApplyConfigurationsFromAssembly(GetType().Assembly);
}

public class TvSorterDbContextFactory : IDesignTimeDbContextFactory<TvSorterDbContext>
{
    public TvSorterDbContext CreateDbContext(string[] args) => new();
}

public class Setting
{
    public string SettingName { get; set; }
    public string SettingValue { get; set; }
}

public class SettingEntityTypeConfiguration : IEntityTypeConfiguration<Setting>
{
    public void Configure(EntityTypeBuilder<Setting> builder)
    {
        builder.ToTable(nameof(Setting));
        builder.HasKey(x => x.SettingName);
    }
}

public class TvShowEntityTypeConfiguration : IEntityTypeConfiguration<TvShow>
{
    public void Configure(EntityTypeBuilder<TvShow> builder)
    {
        builder.HasKey(x => x.TvdbId);

        builder.HasMany(x => x.Episodes)
            .WithOne(x => x.Show)
            .HasForeignKey(x => x.ShowId);
    }
}

public class EpisodeEntityTypeConfiguration : IEntityTypeConfiguration<Episode>
{
    public void Configure(EntityTypeBuilder<Episode> builder) => builder.HasKey(x => x.TvdbId);
}
