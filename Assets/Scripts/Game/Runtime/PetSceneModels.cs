using PCShopSell.Core.Home;
using UnityEngine;

namespace PCShopSell.Game.Runtime
{
    internal static partial class PetSceneModels
    {
        private static readonly Color Ink = new Color(.17f,.15f,.14f);

        internal static void BuildFurniture(Transform root, FurnitureDef def, bool collider)
        {
            int count = PetShopCatalog.HouseCapacity(def.Id);
            if (count == 0)
            {
                bool ball = PetShopCatalog.IsDogToy(def.Id);
                int tier = PetShopCatalog.ToyTier(def.Id);
                var mat = new VenueMesh();
                mat.Cushion(Vector3.up*.023f,.36f,.045f,.34f,.032f,
                    tier == 2 ? PropForms.Wood("AE895E") : PropForms.Pigment("898B6D"));
                mat.Build(root,"ToyMat");
                if (collider)
                {
                    var pick=root.gameObject.AddComponent<BoxCollider>();
                    pick.center=Vector3.up*.04f;pick.size=new Vector3(.36f,.08f,.34f);
                }
                var toy=BuildToy(root,ball,tier).transform;
                toy.localPosition=ball ? Vector3.up*.113f : new Vector3(-.034f,.054f,-.11f);
                if(!ball)toy.localRotation=Quaternion.Euler(0,19f,0);
                return;
            }
            BoardingRoom(root, (float)def.Width, (float)def.Depth, count, collider);
        }

        internal static GameObject BuildToy(Transform root, bool ball, int tier)
        {
            var rootToy = PropForms.Group(root,ball ? "SoftBall" : "Wand");
            string id = PetShopCatalog.ToyFixture(ball,tier);
            var model = SceneProductArt.Load(id);
            var art = Object.Instantiate(model,rootToy,false).transform;
            art.localScale = Vector3.one*(ball ? .14f : .30f);
            art.localPosition = ball ? Vector3.down*.07f : Vector3.forward*.14f;
            return rootToy.gameObject;
        }
    }
}
