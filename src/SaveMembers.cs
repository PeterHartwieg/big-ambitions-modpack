using System;
using System.Collections.Generic;
using System.Linq;
using BAModAPI.Services;
using BigAmbitions.ModsInternal;
using HARTModPack.Core;

namespace HARTModPack
{
    // Keeps the save's record of its pack members (Core/SaveRecord) and compares it once each time a save loads.
    // Part of the member checker, so it also runs while the integrated gameplay stands down. The record stays in the
    // save when the pack is switched off: it says what the save was last played with, whoever saves it next.
    static class SaveMembers
    {
        static readonly Action callback = Save;
        static Action observed;
        static bool listening;
        static GameInstance seen;

        public static void Start()
        {
            if (listening) return;
            listening = true;
            UnityLifecycleProvider.OnUpdate += Watch;
            // A load can start while the game rescans and lists no mods, so each full list is noted when it is complete.
            ModDiscoveryRegistry.OnDiscoveryUpdated += Remember;
            Remember();
        }

        public static void Stop()
        {
            listening = false;
            UnityLifecycleProvider.OnUpdate -= Watch;
            ModDiscoveryRegistry.OnDiscoveryUpdated -= Remember;
            GlobalEvents.onSaveGame -= callback;
            observed = null;
            seen = null;
        }

        static void Remember()
        {
            try { GameScan.RememberMods(); }
            catch (Exception ex) { Log.Warn("Couldn't note the game's mods for the save check: " + ex.Message); }
        }

        // The game clears its events for every load, so both subscriptions follow it from here.
        static void Watch()
        {
            if (!listening) return;
            var current = GlobalEvents.onSaveGame;
            if (current == null || !ReferenceEquals(current, observed))
            {
                if (current == null || !current.GetInvocationList().Contains(callback)) GlobalEvents.onSaveGame += callback;
                observed = GlobalEvents.onSaveGame;
            }
            var game = SaveGameManager.Current;
            if (ReferenceEquals(game, seen)) return;
            seen = game;
            // Late: after the city's own mods have started. Runs at once if the save has finished loading already.
            if (game != null) GlobalEvents.RegisterOnGameLoadedLateCallback(() => Loaded(game));
        }

        static void Loaded(GameInstance game)
        {
            try
            {
                if (!listening || !ReferenceEquals(game, SaveGameManager.Current)) return;
                // Game-loaded also fires when character creation opens, before the city exists.
                if (game.BuildingRegistrations == null || game.BuildingRegistrations.Count == 0) return;
                var record = SaveRecord.Parse(Read(game));
                var members = Members();
                if (members == null) { Log.Warn("Save check skipped: the game is still rescanning its mods."); return; }
                var changes = SaveCheck.Compare(record, members);
                foreach (string line in SaveCheck.LogLines(record, changes, game.Day)) Log.Info(line);
                string notice = SaveCheck.Notice(record, changes);
                if (notice != null) PackRunner.NotifyPlayer(notice);
            }
            catch (Exception ex) { Log.Error("Save check failed: " + ex); }
        }

        // Runs inside the game's save, which has no catch around this event: never let it throw, and never log.
        // When the running mods can't be told, the previous record stays.
        static void Save()
        {
            try
            {
                var game = SaveGameManager.Current;
                if (game == null) return;
                var members = Members();
                if (members == null) return;
                string text = SaveRecord.Next(SaveRecord.Parse(Read(game)), members, game.Day).ToText();
                if (game.modData == null) game.modData = new Dictionary<string, string>();
                game.modData[SaveRecord.Key] = text;
            }
            catch (Exception) { }
        }

        // Every pack member, On when the game has started all of it. Null when the running mods can't be told right now.
        static List<MemberStatus> Members()
        {
            var running = GameScan.Running();
            return running == null ? null : StatusEvaluator.Evaluate(new PackSnapshot { Loaded = running });
        }

        static string Read(GameInstance game)
        {
            string text;
            return game.modData != null && game.modData.TryGetValue(SaveRecord.Key, out text) ? text : null;
        }
    }
}
