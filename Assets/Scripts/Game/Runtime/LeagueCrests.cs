using UnityEngine;

namespace PCShopSell.Game.Runtime
{
    internal static class LeagueCrests
    {
        private static readonly Sprite[] Badges = new Sprite[36];
        internal static Sprite Get(int id)
        {
            if ((uint)id >= Badges.Length) return null;
            if (Badges[id] != null) return Badges[id];
            var atlas = Resources.Load<Texture2D>("UiArt/LeagueCrests");
            if (atlas == null) return null;
            int side = atlas.width / 6;
            var rect = new Rect(id % 6 * side, (5 - id / 6) * side, side, side);
            return Badges[id] = Sprite.Create(atlas, rect, Vector2.one * .5f, side, 0, SpriteMeshType.FullRect);
        }
    }
}
