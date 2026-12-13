using CupheadMusicPlayer.Engine;
using CupheadMusicPlayer.Engine.Memory;
using CupheadTrainingApp.Services;
using Microsoft.Data.Sqlite;

namespace CupheadTrainingApp.Native;

internal static class TrackerVerification
{
    public static void Run(Action<bool, string> check)
    {
        string path = Path.Combine(Path.GetTempPath(), "cuphead-tracker-audit-" + Guid.NewGuid() + ".db");
        try
        {
            using var database = new RunDatabase(path);
            var baseLoadout = new TrainingLoadout(TrainingLoadout.Lobber, TrainingLoadout.Spread, TrainingLoadout.None, TrainingLoadout.None);
            AttemptSample Sample(string scene, float time, bool ending = false, bool won = false) =>
                new(scene, time, ending, won, won ? time - .25f : 0, PointerVersion.Steam115, baseLoadout);
            int Deaths(string category) => database.GetCategoryActivity(category).Count(row => row.IsDeath);

            using (var tracker = new AttemptTracker(database))
            {
                tracker.Observe(Sample("scene_level_slime", 1));
                tracker.Observe(Sample("scene_level_slime", 10, true, true));
                tracker.Observe(Sample("scene_level_slime", 11, true, true));
                var stats = database.GetCategoryStats("1-1")["Goopy Le Grande"];
                check(stats.Clears == 1 && stats.BestClearSeconds == 9.75, "A held victory records the scoring time once");
                tracker.Observe(Sample("scene_map_world_1", 0));
            }
            using (var tracker = new AttemptTracker(database))
            {
                tracker.Observe(Sample("scene_level_slime", 2));
                tracker.Observe(Sample("scene_level_slime", float.NaN));
                tracker.Observe(Sample("scene_level_slime", 3));
                check(Deaths("1-1") == 0, "An invalid timer must not look like a death");
                tracker.Observe(Sample("scene_level_slime", 0));
                check(Deaths("1-1") == 1, "A timer reset during play records one death");
                tracker.Observe(Sample("scene_level_slime", .1f));
                check(Deaths("1-1") == 1, "Repeated reset samples do not record extra deaths");
            }
            using (var tracker = new AttemptTracker(database))
            {
                int deaths = Deaths("1-1");
                tracker.Observe(Sample("scene_level_slime", 3));
                tracker.Observe(Sample("scene_level_slime", 3) with
                {
                    Loading = true
                });
                tracker.Observe(Sample("scene_level_slime", 0));
                check(Deaths("1-1") == deaths, "A manual retry after loading is not a death");
            }
            using (var tracker = new AttemptTracker(database))
            {
                tracker.Observe(Sample("scene_level_dice_palace_cigar", 2));
                tracker.Observe(Sample("scene_level_dice_palace_cigar", 3, true));
                tracker.Observe(Sample("scene_level_dice_palace_cigar", 0, true));
                int deaths = Deaths("1-1");
                tracker.Observe(Sample("scene_level_dice_palace_main", 0, true));
                check(Deaths("1-1") == deaths, "The King Dice board must not repeat a miniboss death");
                tracker.Observe(Sample("scene_level_dice_palace_main", 1));
                tracker.Observe(Sample("scene_level_dice_palace_main", 2));
                tracker.Observe(Sample("scene_level_dice_palace_main", 0));
                check(Deaths("1-1") == deaths + 1, "A new King Dice attempt can record another death");
            }
            using (var tracker = new AttemptTracker(database))
            {
                int deaths = Deaths("1-1");
                tracker.Observe(Sample("scene_level_dice_palace_cigar", 2));
                tracker.Observe(Sample("scene_level_dice_palace_cigar", 5, true, true));
                tracker.Observe(Sample("scene_level_dice_palace_main", 0, true, true));
                check(Deaths("1-1") == deaths && database.GetCategoryStats("1-1")["King Dice"].Clears == 0,
                    "A miniboss win does not count as a King Dice clear or death");
                tracker.Observe(Sample("scene_level_dice_palace_main", 1));
                tracker.Observe(Sample("scene_level_dice_palace_main", 10, true, true));
                check(database.GetCategoryStats("1-1")["King Dice"].Clears == 1,
                    "A fresh board victory completes King Dice");
            }
            using (var tracker = new AttemptTracker(database))
            {
                int deaths = Deaths("1-1");
                tracker.Observe(Sample("scene_level_slime", 3));
                tracker.Pause();
                check(tracker.LiveAttempt == null, "Pausing clears the live attempt");
                tracker.Observe(Sample("scene_level_slime", 0));
                check(Deaths("1-1") == deaths, "Resuming after pause must not invent a timer-reset death");
            }
            using (var tracker = new AttemptTracker(database))
            {
                var legacy = new TrainingLoadout(TrainingLoadout.Lobber, TrainingLoadout.Roundabout, TrainingLoadout.None, TrainingLoadout.None);
                tracker.Observe(Sample("scene_level_slime", 1) with
                {
                    Version = PointerVersion.Steam100,
                    Loadout = legacy
                });
                tracker.Observe(Sample("scene_level_slime", 8, true, true) with
                {
                    Version = PointerVersion.Steam100,
                    Loadout = legacy
                });
                check(database.GetCategoryStats("legacy")["Goopy Le Grande"].Clears == 1, "Legacy clears retain their category");
            }
            using (var tracker = new AttemptTracker(database))
            {
                int before = database.ExportBackup().Attempts.Count;
                tracker.Observe(Sample("scene_level_slime", 1) with
                {
                    Loadout = baseLoadout with
                    {
                        Charm = TrainingLoadout.ChaliceCharm
                    }
                });
                tracker.Observe(Sample("scene_level_slime", 8, true, true));
                check(database.ExportBackup().Attempts.Count == before, "Rejected equipment remains excluded through victory");
            }
            using (var tracker = new AttemptTracker(database))
            {
                var peashooter = new TrainingLoadout(TrainingLoadout.Peashooter, TrainingLoadout.None, TrainingLoadout.None, TrainingLoadout.None);
                tracker.Observe(Sample("scene_level_platforming_1_1F", 20) with
                {
                    Loadout = peashooter
                });
                tracker.Observe(Sample("scene_win", 100) with
                {
                    Loadout = peashooter
                });
                check(database.GetCategoryStats("1-1")["Forest Follies"].BestClearSeconds == 20,
                    "Run and Gun results freeze the last gameplay time");
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(path);
        }
    }
}
