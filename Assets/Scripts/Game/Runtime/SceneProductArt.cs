using System;
using System.Collections.Generic;
using UnityEngine;

namespace PCShopSell.Game.Runtime
{
    // The same imported mesh serves every copy on shelves, on display tables and in customers' hands.
    internal sealed class SceneProductArt : MonoBehaviour
    {
        private static readonly Dictionary<string, GameObject> Models = new Dictionary<string, GameObject>();
        private MeshFilter _filter;
        private MeshRenderer _renderer;
        private string _id;
        private string _sample;
        private Vector3 _limits;

        internal static GameObject Load(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (id == PCShopSell.Core.Home.Gifts.Beer) id = PCShopSell.Core.Home.Gifts.Soda;
            if (id == "football:shirt") id = "clothing:sport_basic";
            const string faulty = ":faulty";
            if (id.EndsWith(faulty, StringComparison.Ordinal)) id = id.Substring(0, id.Length - faulty.Length);
            if (PCShopSell.Core.Session.WorkshopContent.IsCustom(id)) return WorkshopLibrary.Model(id);
            if (!Models.TryGetValue(id, out var model))
            {
                model = Resources.Load<GameObject>("SceneProps/" + id.Replace(':','_'));
                Models.Add(id, model);
            }
            return model;
        }

        internal static SceneProductArt Slot(Transform parent, Vector3 at, Vector3 limits, string sample)
        {
            var go = new GameObject("陈列位", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            var item = go.AddComponent<SceneProductArt>();
            item._filter = go.GetComponent<MeshFilter>();
            item._renderer = go.GetComponent<MeshRenderer>();
            item._limits = limits;
            item._sample = sample;
            item.Show(sample);
            return item;
        }

        // The flea-market diorama has a fixed assortment, including on a baked map.
        internal static void FixedDisplay(Transform parent, Vector3 at, Vector3 limits, string id)
        {
            var model = Load(id);
            if (model == null) return;
            var display = Instantiate(model, parent, false).transform;
            if (!display.gameObject.activeSelf) display.gameObject.SetActive(true);
            display.name = id;
            display.localPosition = at;
            display.localScale = Fit(display.GetComponent<MeshFilter>().sharedMesh, limits);
        }

        private static Vector3 Fit(Mesh mesh, Vector3 limits)
        {
            Vector3 size = mesh.bounds.size;
            return Vector3.one * Mathf.Min(limits.x / size.x, Mathf.Min(limits.y / size.y, limits.z / size.z));
        }

        internal void Show(string id)
        {
            if (id != null && _id != id)
            {
                var model = Load(id) ?? Load(_sample);
                if (model == null) { gameObject.SetActive(false); return; }
                _filter.sharedMesh = model.GetComponent<MeshFilter>().sharedMesh;
                _renderer.sharedMaterials = model.GetComponent<MeshRenderer>().sharedMaterials;
                transform.localScale = Fit(_filter.sharedMesh, _limits);
                gameObject.name = id;
                _id = id;
            }
            if (gameObject.activeSelf != (id != null)) gameObject.SetActive(id != null);
        }

        internal static void Furniture(Transform parent, GameObject model, Vector3 size, Vector3 foot)
        {
            var installed = Instantiate(model, parent, false).transform;
            installed.localPosition = foot;
            var bounds = installed.GetComponent<MeshFilter>().sharedMesh.bounds.size;
            installed.localScale = new Vector3(size.x / bounds.x, size.y / bounds.y, size.z / bounds.z);
        }
    }
}
