// --------------------------------------------------------------------------------------------------------------------
// <copyright file="ServiceCollectionExtensions.cs" company="TVSorter">
//   2025 - Andrew Jackson & Nicolas Pierre
// </copyright>
// <summary>
//   Registers the services of the library.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

using Microsoft.Extensions.DependencyInjection;
using TVSorter.Data;
using TVSorter.Data.TvdbV2;
using TVSorter.Files;
using TVSorter.Repostitory;
using TVSorter.Storage;

namespace TVSorter;

/// <summary>
///     Registers the services of the library.
/// </summary>
/// <remarks>
///     The services take an <c>ILogger&lt;T&gt;</c>, so the application has to add logging to the service collection.
/// </remarks>
public static class ServiceCollectionExtensions
{
    /// <summary>
    ///     Adds the storage, data provider, file and repository services of the library.
    ///     The data provider needs the services of TheTvdbDotNet, see its AddTheTvdbDotNet.
    /// </summary>
    /// <param name="services">The service collection to add to.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddTvSorterLib(this IServiceCollection services)
    {
        // Storage. Each service that takes the database context gets its own.
        services.AddTransient<TvSorterDbContext>();
        services.AddSingleton<IStorageProvider, SQLLiteProvider>();
        services.AddSingleton<ISettingsRepository, SettingsRepository>();

        // Migration of the legacy XML storage.
        services.AddSingleton<IStorageMigration, Version2Migration>();
        services.AddSingleton<IStorageMigration, Version3Migration>();
        services.AddSingleton<IStorageMigration, Version4Migration>();
        services.AddSingleton<IStorageMigration, Version5Migration>();
        services.AddTransient<ITextReaderProvider, TextReaderProvider>();
        services.AddSingleton<IXmlValidator, XmlValidator>();
        services.AddSingleton<IXmlMigration, XmlMigration>();
        services.AddSingleton<XMLToSQLMigration>();

        // Data provider.
        services.AddSingleton<IStreamWriter, StreamWriter>();
        services.AddSingleton<IDataProvider, TvdbV2>();

        // Files and shows.
        services.AddSingleton<ITvShowRepository, TvShowRepository>();
        services.AddSingleton<IScanManager, ScanManager>();
        services.AddSingleton<IFileResultManager, FileResultManager>();
        services.AddSingleton<IFileManager, FileManager>();
        services.AddSingleton<IFileSearch, FileSearch>();

        return services;
    }
}
