using System;
using UnityEngine;

namespace BendyCheats
{
    /// <summary>
    /// The GAME column: chapters and unlocks. Unlike the other cheats, two of these change things that stay changed:
    /// Unlock All Chapters writes to the save file, and Unlock Achievements goes to the Steam account.
    /// </summary>
    internal static class GameCheats
    {
        // ------------------------------------------------------------------ load chapter

        private static readonly string[] Chapters = { "Chapter 1", "Chapter 2", "Chapter 3", "Chapter 4", "Chapter 5", "Archives" };

        /// <summary>Empty on the title screen: see InGame.</summary>
        public static string[] ChapterNames() => InGame() ? Chapters : new string[0];

        /// <summary>
        /// True once you are playing a save. On the title screen no save is chosen yet, and sending the game to a
        /// chapter from there crashed it: so Load Chapter only works from inside a chapter.
        /// </summary>
        private static bool InGame()
        {
            try
            {
                var game = GameManager.Instance;
                if (game == null || game.Player == null || game.CurrentChapter == null) return false;
                var data = game.GameData;
                if (data == null || data.CurrentSaveFile == null) return false;
                return UnityEngine.Object.FindObjectOfType<TitleScreenController>() == null;
            }
            catch { return false; }
        }

        /// <summary>
        /// The chapters are five scenes, named CH1 to CH5. The game's own "go to chapter" is used
        /// (ChapterController.LoadChapter, what the end of a chapter calls). The chapter starts from its beginning,
        /// also when it is the one you are in; the progress the save had in that chapter is replaced.
        /// </summary>
        public static void LoadChapter(int index)
        {
            // The archives (the museum the game unlocks when you finish it) are one more scene, loaded the same way;
            // they keep nothing in the save file.
            string scene = index == 5 ? "Archives" : "CH" + (index + 1);
            try
            {
                if (!InGame()) { Plugin.Logger.LogMessage("Load Chapter: not on the title screen. Start or continue a save first."); return; }
                Plugin.Logger.LogMessage($"Load Chapter: {scene}.");
                Time.timeScale = 1f;

                // A chapter reads its own block of the save file as it starts (which objectives are done, what you
                // carry). The game makes that block when the story reaches the chapter, so a save that has not got
                // there has none, and the chapter then waits for ever on a black screen. A fresh block means: start
                // this chapter from its beginning. The save's chapter number follows, so Continue returns here.
                var file = GameManager.Instance.GameData.CurrentSaveFile;
                switch (index)
                {
                    case 0: file.CH1Data = new CH1DataVO(); break;
                    case 1: file.CH2Data = new CH2DataVO(); break;
                    case 2: file.CH3Data = new CH3DataVO(); break;
                    case 3: file.CH4Data = new CH4DataVO(); break;
                    case 4: file.CH5Data = new CH5DataVO(); break;
                }
                if (index < 5) file.CurrentChapter = index + 1;
                GameManager.Instance.CurrentChapter.LoadChapter(scene);
            }
            catch (Exception e) { Plugin.Logger.LogWarning($"Load Chapter {scene}: {e.Message}"); }
        }

        // ------------------------------------------------------------------ unlock all chapters

        /// <summary>The save data has one "has chapter" switch for each of chapters 2 to 5. All on, then saved.</summary>
        public static void UnlockChapters()
        {
            try
            {
                var game = GameManager.Instance;
                var data = game != null ? game.GameData : null;
                if (data == null) return;
                data.HasChapter02 = data.HasChapter03 = data.HasChapter04 = data.HasChapter05 = true;
                // The game cannot save at some moments (a chapter's opening, say). The chapters are unlocked all the
                // same, and are written to the save file the next time the game saves.
                try { game.GameDataManager.Save(); Plugin.Logger.LogMessage("Unlock All Chapters: done and saved."); }
                catch { Plugin.Logger.LogMessage("Unlock All Chapters: done; the game cannot save right now, it will with its next save."); }
            }
            catch (Exception e) { Plugin.Logger.LogWarning($"Unlock All Chapters: {e.Message}"); }
        }

        // ------------------------------------------------------------------ unlock achievements (asks first)

        private const float SureFor = 4f;           // seconds the "sure?" stays up
        private static float _askedAt = -100f;
        private static float _doneAt = -100f;

        public static string AchievementsLabel()
        {
            if (Time.unscaledTime - _doneAt < 3f) return "Done";
            return Time.unscaledTime - _askedAt < SureFor ? "On Steam, for good. Sure?" : "Unlock Achievements";
        }

        /// <summary>
        /// The game hands achievements straight to Steam, on the account that is logged in, and the mod cannot take
        /// them back. So the first click only asks; a second click within a few seconds does it.
        /// </summary>
        public static void UnlockAchievements()
        {
            if (Time.unscaledTime - _askedAt > SureFor) { _askedAt = Time.unscaledTime; return; }
            _askedAt = -100f;
            try
            {
                var game = GameManager.Instance;
                var achievements = game != null ? game.AchievementManager : null;
                if (achievements == null) return;
                int count = 0;
                for (var name = AchievementName.PICKING_UP_THE_PIECES; name <= AchievementName.SEASONAL_INK_DEMONS_EVE; name++)
                {
                    try { achievements.SetAchievement(name); count++; }
                    catch (Exception e) { Plugin.Logger.LogWarning($"Achievement {name}: {e.Message}"); }
                }
                achievements.StoreStats();
                _doneAt = Time.unscaledTime;
                Plugin.Logger.LogMessage($"Unlock Achievements: {count} sent to Steam.");
            }
            catch (Exception e) { Plugin.Logger.LogWarning($"Unlock Achievements: {e.Message}"); }
        }
    }
}
