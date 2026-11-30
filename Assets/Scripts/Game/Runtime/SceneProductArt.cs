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
            const string faulty = ":faulty";
            if (id.EndsWith(faulty, StringComparison.Ordinal)) id = id.Substring(0, id.Length - faulty.Length);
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

        internal void Show(string id)
        {
            if (id != null && _id != id)
            {
                var model = Load(id) ?? Load(_sample);
                if (model == null) { gameObject.SetActive(false); return; }
                _filter.sharedMesh = model.GetComponent<MeshFilter>().sharedMesh;
                _renderer.sharedMaterial = model.GetComponent<MeshRenderer>().sharedMaterial;
                Vector3 size = _filter.sharedMesh.bounds.size;
                transform.localScale = Vector3.one * Mathf.Min(_limits.x / size.x, Mathf.Min(_limits.y / size.y, _limits.z / size.z));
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
