using System;
using System.Collections.Generic;
using System.Linq;

namespace PCShopSell.Core.Session
{
    public enum FootballFormation { Box, Diamond, Anchor }

    public static class FootballFormations
    {
        // X and Y are metres relative to the middle of the pitch. The striker takes kickoff.
        public static readonly IReadOnlyList<FootballFormation> All =
            Array.AsReadOnly(new[] { FootballFormation.Box, FootballFormation.Diamond, FootballFormation.Anchor });

        public static string Title(FootballFormation formation) => formation switch
        {
            FootballFormation.Box => "2-2",
            FootballFormation.Anchor => "2-1-1",
            _ => "1-2-1"
        };

        public static (float X, float Y) Position(FootballFormation formation, int slot)
        {
            if (slot == 0) return (-28.05f, 0);
            return formation switch
            {
                FootballFormation.Box => slot switch { 1 => (-14, -7), 2 => (-4, -7), 3 => (-14, 7), _ => (-4, 7) },
                FootballFormation.Anchor => slot switch { 1 => (-15, -6), 2 => (-2, 0), 3 => (-15, 6), _ => (-9, 0) },
                _ => slot switch { 1 => (-15, 0), 2 => (-2, 0), 3 => (-8, -9), _ => (-8, 9) }
            };
        }

        public static string Role(FootballFormation formation, int slot)
        {
            if (slot == 0) return "门将";
            if (slot == 1 || slot == 3 && formation != FootballFormation.Diamond) return "后卫";
            return slot == 2 || slot == 4 && formation == FootballFormation.Box ? "前锋" : "中场";
        }
    }

    public readonly struct FootballPlayerProfile
    {
        public readonly int Pace, Control, Passing, Shooting, Defense, Stamina, Keeping;
        public FootballPlayerProfile(int pace, int control, int passing, int shooting, int defense, int stamina, int keeping)
        {
            Pace = pace; Control = control; Passing = passing; Shooting = shooting;
            Defense = defense; Stamina = stamina; Keeping = keeping;
        }

        public static FootballPlayerProfile Standard { get; } = new(60, 60, 60, 60, 60, 60, 60);
        private static readonly string[] Keepers = { "life_coach", "res_coder", "resident_maoning", "resident_quyuan" };

        public static FootballPlayerProfile For(string id)
        {
            if (string.IsNullOrEmpty(id)) return Standard;
            if (id == GameSession.FiveAsidePlayerId) return new(63, 65, 61, 61, 57, 64, 45);
            var club = FootballClubs.OfPlayer(id);
            bool keeper = club?.Lineup[0] == id || Keepers.Contains(id);
            uint seed = 2166136261;
            foreach (char c in id) seed = unchecked((seed ^ c) * 16777619);
            var random = new Random((int)(seed & int.MaxValue));
            int archetype = random.Next(5);
            int Stat(int special, int center = 59) => Math.Clamp(center + random.Next(-12, 13) + (archetype == special ? 13 : 0), 30, 88);
            return new FootballPlayerProfile(Stat(0), Stat(1), Stat(2), Stat(3, keeper ? 45 : 60),
                Stat(4), Stat(0, 63), Stat(4, keeper ? 73 : 37));
        }

        public double Attack => .32 * Shooting + .25 * Passing + .18 * Control + .15 * Pace + .10 * Stamina;
        public double Defend => .49 * Defense + .22 * Pace + .17 * Stamina + .12 * Control;
        public int Fit(string role) => (int)Math.Round(role switch
        {
            "门将" => Keeping * .84 + Passing * .10 + Defense * .06,
            "后卫" => Defend,
            "中场" => Passing * .43 + Control * .32 + Stamina * .15 + Defense * .10,
            _ => Attack
        });
    }
}
