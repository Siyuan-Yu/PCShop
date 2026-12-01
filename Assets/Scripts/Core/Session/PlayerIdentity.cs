using System;
using System.Globalization;
using System.Linq;
using PCShopSell.Core.Home;

namespace PCShopSell.Core.Session
{
    [Serializable]
    public sealed class PlayerIdentity
    {
        public string Name = "小禾";
        public int Hair, Face, Brows, Eyes, Skin = 3;
        public string StarterOutfit = Outfits.Default;
        public int HairRgb = 0x39302E;
        public const int HairCount = 36, FeatureCount = 12;
        public static readonly string[] SkinColors = { "F8DECB","F4CEB5","EEBF9F","F4B080","DEA780","D09A72","C38B69","B47A54","9F6C4E","895D45","704B38","583C2F" };
        public PlayerIdentity Copy() => (PlayerIdentity)MemberwiseClone();

        public static bool ValidName(string text)
        {
            string name = text?.Trim();
            if (string.IsNullOrEmpty(name) || name.Length > 32 || name.Any(c => char.IsControl(c) || c == '<' || c == '>')) return false;
            if (new StringInfo(name).LengthInTextElements > 12) return false;
            for (int i = 0; i < name.Length; i++)
            {
                var category = CharUnicodeInfo.GetUnicodeCategory(name, i);
                if (category == UnicodeCategory.Format || category == UnicodeCategory.LineSeparator ||
                    category == UnicodeCategory.ParagraphSeparator || category == UnicodeCategory.Surrogate) return false;
                if (char.IsSurrogatePair(name,i)) i++;
            }
            return true;
        }

        internal PlayerIdentity Normalized()
        {
            var copy = Copy();
            copy.Name = ValidName(Name) ? Name.Trim() : "小禾";
            copy.StarterOutfit = Outfits.Get(StarterOutfit)?.StarterOnly == true ? StarterOutfit : Outfits.Default;
            copy.Hair = Clamp(Hair, HairCount);
            copy.Face = Clamp(Face, FeatureCount);
            copy.Brows = Clamp(Brows, FeatureCount);
            copy.Eyes = Clamp(Eyes, FeatureCount);
            copy.Skin = Clamp(Skin, SkinColors.Length);
            copy.HairRgb = HairRgb & 0xffffff;
            return copy;
        }
        private static int Clamp(int index, int count) => Math.Min(count - 1, Math.Max(0, index));
    }

    public sealed partial class SaveData { public PlayerIdentity playerIdentity; }

    public sealed partial class GameSession
    {
        public PlayerIdentity Identity { get; private set; } = new PlayerIdentity();
        public bool CanEditAppearanceAtWardrobe => !IsGameOver && !IsWorking && !IsTimeAdvancing
            && !CityActivityExclusive && ResidenceHasHere(FurnitureRole.Wardrobe);

        public bool UpdateAppearanceAtWardrobe(PlayerIdentity draft)
        {
            if (draft == null || !CanEditAppearanceAtWardrobe) return false;
            var appearance = draft.Normalized();
            appearance.Name = Identity.Name;
            appearance.StarterOutfit = Identity.StarterOutfit;
            bool changed = appearance.Hair != Identity.Hair || appearance.HairRgb != Identity.HairRgb
                || appearance.Face != Identity.Face || appearance.Eyes != Identity.Eyes
                || appearance.Brows != Identity.Brows || appearance.Skin != Identity.Skin;
            Identity = appearance;
            if (changed) RecordAchievement("ACH_NEW_LOOK");
            return true;
        }

        public void InitializeCharacter(PlayerIdentity draft)
        {
            SetIdentity(draft);
            _ownedOutfits.Remove(Outfits.Default);
            _ownedOutfits.Add(Identity.StarterOutfit);
            EquippedOutfit = Identity.StarterOutfit;
        }
        public void SetIdentity(PlayerIdentity identity) => Identity = (identity ?? new PlayerIdentity()).Normalized();
    }
}
