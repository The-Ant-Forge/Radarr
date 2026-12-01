using System;
using System.Diagnostics;
using System.Reflection;
using FluentMigrator;
using FluentMigrator.Runner;
using FluentMigrator.Runner.Generators;
using FluentMigrator.Runner.Initialization;
using FluentMigrator.Runner.Processors;
using Microsoft.Extensions.DependencyInjection;
using NLog;
using NLog.Extensions.Logging;
using Npgsql;
using NzbDrone.Common.Extensions;

namespace NzbDrone.Core.Datastore.Migration.Framework
{
    public interface IMigrationController
    {
        void Migrate(string connectionString, MigrationContext migrationContext, DatabaseType databaseType);
    }

    public class MigrationController : IMigrationController
    {
        private readonly Logger _logger;

        public MigrationController(Logger logger)
        {
            _logger = logger;
        }

        public void Migrate(string connectionString, MigrationContext migrationContext, DatabaseType databaseType)
        {
            var sw = Stopwatch.StartNew();

            _logger.Info("*** Migrating {0} ***", GetLoggableConnectionString(connectionString, databaseType));

            var db = databaseType switch
            {
                DatabaseType.SQLite => ProcessorIdConstants.SQLite,
                DatabaseType.PostgreSQL => ProcessorIdConstants.PostgreSQL,
                _ => throw new NotImplementedException($"Unknown database type: {databaseType}")
            };

            var serviceProvider = new ServiceCollection()
                .AddLogging(b => b.AddNLog())
                .AddFluentMigratorCore()
                .Configure<RunnerOptions>(cfg => cfg.IncludeUntaggedMaintenances = true)
                .ConfigureRunner(builder => builder
                    .AddPostgres15_0()
                    .AddNzbDroneSQLite()
                    .WithGlobalConnectionString(connectionString)
                    .ScanIn(Assembly.GetExecutingAssembly()).For.All())
                .Configure<TypeFilterOptions>(opt => opt.Namespace = "NzbDrone.Core.Datastore.Migration")
                .Configure<ProcessorOptions>(opt =>
                {
                    opt.PreviewOnly = false;
                    opt.Timeout = TimeSpan.FromMinutes(5);
                })
                .Configure<SelectingProcessorAccessorOptions>(cfg =>
                {
                    cfg.ProcessorId = db;
                })
                .Configure<SelectingGeneratorAccessorOptions>(cfg =>
                {
                    cfg.GeneratorId = db;
                })
                .BuildServiceProvider();

            using (var scope = serviceProvider.CreateScope())
            {
                ReleaseForkMigrationVersions(scope.ServiceProvider.GetRequiredService<IMigrationProcessor>());
            }

            using (var scope = serviceProvider.CreateScope())
            {
                var runner = scope.ServiceProvider.GetRequiredService<IMigrationRunner>();

                MigrationContext.Current = migrationContext;

                if (migrationContext.DesiredVersion.HasValue)
                {
                    runner.MigrateUp(migrationContext.DesiredVersion.Value);
                }
                else
                {
                    runner.MigrateUp();
                }

                MigrationContext.Current = null;
            }

            sw.Stop();

            _logger.Debug("Took: {0}", sw.Elapsed);
        }

        // Fork migrations that were shipped under a version number upstream later claimed.
        // Their VersionInfo rows are removed so the upstream migration runs; the fork migration
        // is re-registered at 10000+ and is idempotent.
        private static readonly (long Version, string Description)[] RelocatedForkMigrations =
        {
            (243, "add_last_disk_scan_time")
        };

        private void ReleaseForkMigrationVersions(IMigrationProcessor processor)
        {
            if (!processor.TableExists(null, "VersionInfo"))
            {
                return;
            }

            foreach (var (version, description) in RelocatedForkMigrations)
            {
                if (!processor.Exists("SELECT 1 FROM \"VersionInfo\" WHERE \"Version\" = {0} AND \"Description\" = '{1}'", version, description))
                {
                    continue;
                }

                _logger.Info("Releasing fork migration '{0}' from version {1} so the upstream migration can run", description, version);

                processor.BeginTransaction();
                processor.Execute("DELETE FROM \"VersionInfo\" WHERE \"Version\" = {0} AND \"Description\" = '{1}'", version, description);
                processor.CommitTransaction();
            }
        }

        private static string GetLoggableConnectionString(string connectionString, DatabaseType databaseType)
        {
            if (databaseType != DatabaseType.PostgreSQL)
            {
                return connectionString;
            }

            var builder = new NpgsqlConnectionStringBuilder(connectionString);

            if (builder.Password.IsNotNullOrWhiteSpace())
            {
                builder.Password = "(removed)";
            }

            return builder.ConnectionString;
        }
    }
}
