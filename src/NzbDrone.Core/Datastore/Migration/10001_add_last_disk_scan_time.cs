using FluentMigrator;
using NzbDrone.Core.Datastore.Migration.Framework;

namespace NzbDrone.Core.Datastore.Migration
{
    // Fork-specific migrations live at 10000+ so they never collide with upstream numbering.
    // This migration originally shipped as 243, which upstream later used for mediainfo_multiple_streams;
    // MigrationController removes the stale 243 VersionInfo row so upstream's 243 still runs.
    [Migration(10001)]
    public class add_last_disk_scan_time : NzbDroneMigrationBase
    {
        protected override void MainDbUpgrade()
        {
            if (!Schema.Table("Movies").Column("LastDiskScanTime").Exists())
            {
                Alter.Table("Movies").AddColumn("LastDiskScanTime").AsDateTime().Nullable();
            }
        }
    }
}
