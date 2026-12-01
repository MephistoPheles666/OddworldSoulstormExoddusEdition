using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ExoddusMod.Plugin.Features
{
    /// <summary>
    /// The green, sticky look of a brew-coated thing. A character the game can coat itself (as it does sligs) is
    /// coated by the game; anything else gets its own surfaces turned green and glossy on copies of its materials.
    /// </summary>
    internal sealed class BrewGoo
    {
        private const float GreenShare = 0.7f;
        private const float Gloss = 0.85f;
        private static readonly Color Goo = new Color(0.28f, 0.72f, 0.08f, 1f);
        private static readonly string[] Colours = { "_Color", "_BaseColor", "_MainColor", "_TintColor", "_Tint" };
        private static readonly string[] Shine = { "_Glossiness", "_Smoothness", "_GlossMapScale" };
        private static readonly HashSet<string> Described = new HashSet<string>();

        private readonly List<(Renderer Model, Material[] Own, Material[] Copies)> _painted =
            new List<(Renderer, Material[], Material[])>();
        private global::BrewableCharacter _coatedByTheGame;
        private Color _colour = Goo;
        private float _share = GreenShare;

        /// <param name="colour">Another colour than the brew's green (frost, for instance); the game's own coating,
        /// which is always brew, is then not used.</param>
        public static BrewGoo Put(Transform on, IEnumerable<Renderer> models, Color? colour = null, float share = GreenShare)
        {
            var goo = new BrewGoo { _colour = colour ?? Goo, _share = share };
            var brewable = colour == null ? on.GetComponentInChildren<global::BrewableCharacter>() : null;
            if (brewable != null)
            {
                brewable.SetBrewQuantity(brewable.mMaxBrewQty, true);
                goo._coatedByTheGame = brewable;
                Probe.Note($"GOO {on.name}: coated by the game's own brew, amount {brewable.mMaxBrewQty}");
                return goo;
            }
            foreach (var model in models)
                if (model != null)
                    goo.Paint(model);
            return goo;
        }

        private void Paint(Renderer model)
        {
            Material[] own = model.sharedMaterials;
            Material[] copies = model.materials;     // the renderer's own copies: other things keep theirs
            foreach (var material in copies)
            {
                if (material == null) continue;
                var set = new List<string>();
                foreach (var name in Colours.Where(material.HasProperty))
                {
                    material.SetColor(name, Color.Lerp(material.GetColor(name), _colour, _share));
                    set.Add(name);
                }
                foreach (var name in Shine.Where(material.HasProperty))
                {
                    material.SetFloat(name, Gloss);
                    set.Add(name);
                }
                if (material.HasProperty("_BrewColor"))
                {
                    material.SetColor("_BrewColor", _colour);
                    set.Add("_BrewColor");
                }
                if (material.HasProperty("_EmissionColor"))
                {
                    material.SetColor("_EmissionColor", material.GetColor("_EmissionColor") + _colour * 0.12f);
                    set.Add("_EmissionColor");
                }
                var shader = material.shader == null ? "?" : material.shader.name;
                if (Described.Add(shader))
                    Probe.Note($"GOO shader {shader}: changed {(set.Count == 0 ? "nothing" : string.Join(", ", set))}");
            }
            _painted.Add((model, own, copies));
        }

        public void WashOff()
        {
            if (_coatedByTheGame != null) _coatedByTheGame.SetBrewQuantity(0, false);
            _coatedByTheGame = null;
            foreach (var (model, own, copies) in _painted)
            {
                if (model != null) model.sharedMaterials = own;
                foreach (var copy in copies)
                    if (copy != null)
                        Object.Destroy(copy);
            }
            _painted.Clear();
        }
    }
}
