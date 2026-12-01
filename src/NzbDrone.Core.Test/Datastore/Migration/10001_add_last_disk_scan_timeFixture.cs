using System.Linq;
using Dapper;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Datastore;
using NzbDrone.Core.Datastore.Migration.Framework;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.Datastore.Migration
{
    [TestFixture]
    public class add_last_disk_scan_timeFixture : DbTest
    {
        private ITestDatabase _testDb;

        [SetUp]
        public override void SetupDb()
        {
            SetupContainer();
        }

        private void MigrateToLatest()
        {
            var connectionString = Mocker.Resolve<IConnectionStringFactory>().MainDbConnection.ConnectionString;

            Mocker.Resolve<IMigrationController>().Migrate(connectionString, new MigrationContext(MigrationType.Main), _testDb.DatabaseType);
        }

        private (long Version, string Description)[] GetVersions()
        {
            using var conn = _testDb.OpenConnection();

            return conn.Query<(long Version, string Description)>("SELECT \"Version\", \"Description\" FROM \"VersionInfo\" WHERE \"Version\" IN (243, 10001) ORDER BY \"Version\"").ToArray();
        }

        [Test]
        public void should_run_upstream_243_when_fork_migration_was_recorded_as_243()
        {
            // Simulate a database migrated by an older fork build, where add_last_disk_scan_time shipped as 243
            _testDb = WithTestDb(new MigrationContext(MigrationType.Main, 242) { BeforeMigration = _ => { } });

            using (var conn = _testDb.OpenConnection())
            {
                conn.Execute("ALTER TABLE \"Movies\" ADD COLUMN \"LastDiskScanTime\" DATETIME NULL");
                conn.Execute("INSERT INTO \"VersionInfo\" (\"Version\", \"AppliedOn\", \"Description\") VALUES (243, CURRENT_TIMESTAMP, 'add_last_disk_scan_time')");
            }

            MigrateToLatest();

            GetVersions().Should().BeEquivalentTo(new[]
            {
                (243L, "mediainfo_multiple_streams"),
                (10001L, "add_last_disk_scan_time")
            });
        }

        [Test]
        public void should_add_last_disk_scan_time_on_fresh_database()
        {
            _testDb = WithTestDb(new MigrationContext(MigrationType.Main) { BeforeMigration = _ => { } });

            using var conn = _testDb.OpenConnection();

            conn.Invoking(c => c.Execute("SELECT \"LastDiskScanTime\" FROM \"Movies\""))
                .Should().NotThrow();

            GetVersions().Select(v => v.Version).Should().BeEquivalentTo(new[] { 243L, 10001L });
        }
    }
}
