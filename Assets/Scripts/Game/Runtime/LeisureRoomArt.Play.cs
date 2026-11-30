using PCShopSell.Core.Session;
using PCShopSell.Core.World;
using UnityEngine;
using static PCShopSell.Game.Runtime.VenueMesh;

namespace PCShopSell.Game.Runtime
{
    internal sealed partial class LeisureRoomArt
    {
        internal static void BuildMachineStage(Transform root, Place place, PachinkoPlay play)
        {
            var room = new LeisureRoomArt(root, place, 10, 9);
            room.Shell();
            for (int i = 0; i < LeisureVenueEntrance.PachinkoCabinetCount; i++)
                room.BuildPachinkoCabinet(i, 7, playfield: i == play.Machine);

            var board = play.Board;
            var mesh = room.m;
            Vector3 Point(double x, double y) => LeisurePlayStage.BoardPoint(play.Machine, x, y);
            mesh.Box(Point(.5, .5) + Vector3.forward * .05f, 1.77f, 1.35f, .042f, Finish("venueHonedStone", "737E69"));
            mesh.Arc(Point(.5, .50), Vector3.right * .80f, Vector3.up * .60f, 2, 178, 17, .023f, room.cream);
            foreach (var rail in board.Rails)
                mesh.Rod(Point(rail.X1, rail.Y1), Point(rail.X2, rail.Y2), .021f, room.metal);
            int seed = 0;
            foreach (var peg in board.Pegs)
                mesh.Parts.Lobe(Point(peg.X, peg.Y), V(.016f,.015f,.022f), room.cream, seed++);
            foreach (var slot in board.Slots)
                mesh.Box(Point(slot.X, PachinkoBoard.SlotY + .024), (float)slot.Width * 1.77f, .080f, .035f, room.dark);
            mesh.Build(root, "机柜与钉盘");
        }

        internal static void BuildCardStage(Transform root, Place place, PokerPlay poker, string outfit, Vector3[] spots)
        {
            var art = new LeisureRoomArt(root, place, 10, 9);
            var mesh = art.m;
            Prims.Box(root, "牌室地面", V(0,-.08f,0), V(13,.16f,12),
                DistrictFinishes.Tile("suburbCement", new Vector2(4,4), ArtDirection.Hex("C8B399")));
            mesh.Box(V(0,1.39f,3.04f), 12, 2.8f, .16f, art.wall);
            mesh.Box(V(0,.53f,2.93f), 12, 1.06f, .09f, Finish("roomLimewash","8F997D"));
            float width = poker.Players.Length == 4 ? 2.9f : 4.05f;
            art.Table(Vector3.zero, width, 2.08f, false, contactShadow: false);
            mesh.Cushion(V(0,1.043f,0), width-.18f, .045f, 1.91f, .085f, Finish("venueUpholstery","657048"));
            string[] looks = { "", "keeper_phone", "life_ming", "res_flower", "keeper_agent", "landlady", "life_coach", "jie" };
            for (int i = 0; i < spots.Length; i++)
            {
                var inward = LeisurePlayStage.FaceTable(spots[i]);
                var rotation = Quaternion.LookRotation(inward);
                art.Chair(spots[i], rotation.eulerAngles.y + 180, art.timber);
                var skin = ArtDirection.Hex("F2CBA6");
                var figure = i == 0 ? Prims.Figure(root, "玩家", ArtDirection.Clay, skin, 1, FigureAppearance.Player)
                    : Prims.FigureForPerson(root, "牌友" + i, ArtDirection.Clay, skin, 1, poker.Players[i].PersonId ?? looks[i]);
                if (i == 0 && !string.IsNullOrEmpty(outfit)) Prims.Dress(figure, outfit);
                figure.transform.localPosition = spots[i];
                figure.transform.localRotation = rotation;
                figure.GetComponent<FigureMotion>().SetVenueSeatHeight(.61f);
                foreach (var renderer in figure.GetComponentsInChildren<SkinnedMeshRenderer>()) renderer.updateWhenOffscreen = true;
            }
            art.LightAt(V(.5f,3.4f,.75f), 6, 2f);
            mesh.Build(root, "牌桌与座椅");
        }
    }
}
