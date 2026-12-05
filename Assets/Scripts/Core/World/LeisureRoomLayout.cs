namespace PCShopSell.Core.World
{
    // Dimensions are in metres from the centre of the entrance, along the room's local axes.
    public static class LeisureRoomLayout
    {
        public readonly struct Spot
        {
            public readonly float X, Floor, Z, Facing, SeatHeight;
            public Spot(float x, float floor, float z, float facing, float seatHeight = 0)
            {
                X = x; Floor = floor; Z = z; Facing = facing; SeatHeight = seatHeight;
            }
        }

        public static int DiningRows(int tier) => tier == 1 ? 1 : tier == 3 ? 3 : 2;
        public static int DiningColumns(int tier) => tier >= 2 ? 2 : 1;
        public static (float x, float z) DiningTable(Place p, int table)
        {
            int rows = DiningRows(p.Tier), cols = DiningColumns(p.Tier);
            int side = table / (rows * cols) % 2, row = table / cols % rows, col = table % cols;
            return ((float)p.Width * ((side == 0 ? -.255f : .255f) + (col - (cols - 1) * .5f) * .13f),
                (float)p.Depth * (rows == 1 ? .46f : .21f + .45f * row / (rows - 1)));
        }

        public static float StageX(Place p) => p.Tier >= 2 ? -(float)p.Width * .085f : 0;
        public static float MicrophoneZ(Place p) => (float)p.Depth - 2.32f;
        public const int BarStoolCount = 5, BarPlayerSeat = 0;
        public static float BarStoolX(Place p, int index) => (index - 2) * (float)p.Width * .115f;
        public const float BarCounterHeight = 1.05f;
        public static float BarStoolZ(Place p) => (float)p.Depth - 3.76f;
        public static float BarCupZ(Place p) => (float)p.Depth - 3.09f;
        public static int BarTableCount(Place p) => p.Tier switch { 1 => 3, 2 => 5, 3 => 2, _ => 1 };
        public static (float x, float z) BarTable(Place p, int index)
        {
            bool sideTable = p.Tier == 3 || index >= 3;
            float x = p.Tier == 0 ? .34f : sideTable ? (index % 2 * 2 - 1) * .29f : (index - 1) * .29f;
            float z = p.Tier == 0 ? .40f : index >= 3 ? .53f : .27f;
            return (x * (float)p.Width, z * (float)p.Depth);
        }
        public static float CardTableZ(Place p) => (3.75f + (float)p.Depth) * .5f + .39f;

        public static bool TrySpot(Place p, int index, out Spot spot)
        {
            spot = default;
            if (p == null || index < 0) return false;
            float d = (float)p.Depth, w = (float)p.Width;
            switch (p.Business)
            {
                case "venue_restaurant":
                    var table = DiningTable(p, index / 4);
                    int side = index % 2 == 0 ? -1 : 1;
                    spot = new Spot(table.x + (index % 4 < 2 ? -.69f : .69f), .09f,
                        table.z + side * 1.13f, side < 0 ? 0 : 180, .51f);
                    return true;
                case "venue_bar":
                    if (index >= BarStoolCount) return false;
                    spot = new Spot(BarStoolX(p, (index + 2) % BarStoolCount), .09f, BarStoolZ(p), 0, .81f);
                    return true;
                case "venue_ktv":
                    if (index < 2)
                        spot = new Spot(StageX(p) + (index == 0 ? -1.38f : 1.38f) - .21f,
                            .27f, MicrophoneZ(p) + .28f, 180);
                    else
                    {
                        if (index > 7) return false;
                        float x = w * (p.Tier == 1 ? -.21f : .19f), z = d * (p.Tier == 0 ? .61f : .63f);
                        int cushion = (index - 2) % 3 - 1;
                        spot = index < 5 ? new Spot(x - 1.10f - cushion * (4.85f - .46f) / 3,
                            .09f, z - 1.98f, 0, .67f) : new Spot(x + 1.95f, .09f,
                            z + .52f - cushion * (4.02f - .46f) / 3, -90, .67f);
                    }
                    return true;
                case "venue_cinema":
                    int rows = p.Tier == 1 ? 4 : 3;
                    if (index >= rows * 6) return false;
                    int row = (index / 6 + 1) % rows, col = (index % 6 + 2) % 6;
                    spot = new Spot(-4.9f + col * 1.33f, .12f + row * .16f,
                        d - 4 - row * 1.50f, 0, .625f);
                    return true;
                case "venue_poker":
                    if (index >= 4) return false;
                    float center = CardTableZ(p);
                    spot = index switch {
                        0 => new Spot(.72f, -2.68f, center - 1.28f, 0, .60f),
                        1 => new Spot(.72f, -2.68f, center + 1.28f, 180, .60f),
                        2 => new Spot(2.22f, -2.68f, center, -90, .60f),
                        _ => new Spot(-.78f, -2.68f, center, 90, .60f) };
                    return true;
                case "venue_claw":
                    if (index > 1) return false;
                    spot = new Spot(index==0?-1.65f:1.65f,.09f,d-3.36f,0);
                    return true;
                case "venue_billiards":
                    if (index > 1) return false;
                    spot = new Spot(-3.2f+(index==0?-.75f:.75f),.09f,d-5+(index==0?-1.86f:1.86f),index==0?0:180);
                    return true;
                default: return false;
            }
        }
    }
}
