using ScrapNation.Core;
using UnityEngine;

namespace ScrapNation.Presentation
{
    public sealed class ResidentGear : MonoBehaviour
    {
        public int ResidentId { get; private set; }
        public SpriteRenderer Cart, Load, Harpoon, Shoulder, Bracer, Chest, Visor;
        private HumanoidV03 _body;

        public void Bind(int id, LivingYardView art)
        {
            ResidentId = id;
            if (_body) return;
            _body = GetComponent<HumanoidV03>();
            var spine = transform.Find("Pelvis/Spine");
            var arm = spine.Find("UpperArm_Near");
            Cart = Layer(transform, art.cart, .62f, .47f, 43);
            Load = Layer(transform, art.load, .74f, .80f, 42);
            Harpoon = Layer(spine, art.harpoon, -.25f, .36f, -2);
            Harpoon.transform.localRotation = Quaternion.Euler(0, 0, 20);
            Shoulder = Layer(arm, art.shoulder, .01f, -.04f, 40);
            Bracer = Layer(arm.Find("Forearm_Near"), art.bracer, 0, -.12f, 41);
            Chest = Layer(spine, art.chest, .03f, .10f, 28);
            Visor = Layer(spine.Find("Neck/Head"), art.visor, .02f, .09f, 44);
        }

        private static SpriteRenderer Layer(Transform parent, Sprite sprite, float x, float y, int order)
        {
            var renderer = new GameObject(sprite.name).AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(parent, false);
            renderer.transform.localPosition = new Vector3(x, y);
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            return renderer;
        }

        public void Show(Collector npc)
        {
            bool cart = npc.Trade == Trade.Carter || npc.Trade == Trade.Harpooner;
            bool iron = npc.Trade == Trade.Ironworker;
            Outfit outfit = HumanoidV03.Yard;
            if ((npc.Id & 1) == 0) outfit |= Outfit.Boots;
            if (npc.Id >= 3) outfit |= Outfit.Goggles;
            if (npc.Trade == Trade.Harpooner) outfit |= Outfit.Jacket | Outfit.Scarf | Outfit.Boots;
            if (iron) outfit |= Outfit.Jacket | Outfit.Boots;
            if (_body.Appearance != outfit) _body.Dress(outfit);
            _body.SetLanternHidden(!iron);
            Cart.enabled = cart;
            Load.enabled = cart && npc.Cargo > 0;
            Harpoon.enabled = npc.Trade == Trade.Harpooner;
            Shoulder.enabled = iron || npc.Plates >= 1;
            Bracer.enabled = iron || npc.Plates >= 2;
            Chest.enabled = iron || npc.Plates >= 3;
            Visor.enabled = iron;
            Color metal = iron ? new Color(.72f,.93f,1f) : new Color(1f,.79f,.58f);
            Shoulder.color = Bracer.color = Chest.color = metal;
        }
    }
}
