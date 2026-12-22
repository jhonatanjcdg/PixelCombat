using UnityEngine;

namespace PixelFrontier.UI
{
    /// <summary>
    /// Commercial 9-slice pixel-art UI kit loaded from Resources/UIStyleKit.
    /// Provides unified windows, wood/parchment subpanels, input fields, title banner, and Primary/Secondary/Danger buttons.
    /// </summary>
    [CreateAssetMenu(fileName = "UIStyleKit", menuName = "PixelFrontier/UI Style Kit")]
    public sealed class UIStyleKitSO : ScriptableObject
    {
        [Header("Windows & Surfaces (9-Slice)")]
        public Sprite windowMain;
        public Sprite cardWood;
        public Sprite cardParchment;
        public Sprite inputField;
        public Sprite titleBanner;

        [Header("Buttons (9-Slice Normal & Pressed)")]
        public Sprite btnPrimaryNormal;
        public Sprite btnPrimaryPressed;
        public Sprite btnSecondaryNormal;
        public Sprite btnSecondaryPressed;
        public Sprite btnDangerNormal;
        public Sprite btnDangerPressed;

        [Header("Combat and pets")]
        public Sprite sword;
        public Sprite shield;
        public Sprite star;
        public Sprite food;
        public Sprite compare;
        public Sprite heart;

        [Header("Resources and rewards")]
        public Sprite gold;
        public Sprite token;
        public Sprite gem;
        public Sprite chest;
        public Sprite bag;
        public Sprite card;
        public Sprite furnace;
        public Sprite hammer;
        public Sprite herb;
        public Sprite trap;
        public Sprite ingot;

        [Header("Navigation and social")]
        public Sprite play;
        public Sprite exit;
        public Sprite scroll;
        public Sprite map;
        public Sprite settings;
        public Sprite friends;
        public Sprite coop;
        public Sprite search;
        public Sprite lockIcon;
        public Sprite create;
        public Sprite vanguard;
        public Sprite mystic;
        public Sprite gear;
        public Sprite spark;
        public Sprite dash;

        [Header("Quest targets")]
        public Sprite slime;
        public Sprite bat;
        public Sprite beetle;
        public Sprite wolf;
        public Sprite mushroom;
        public Sprite skeleton;
        public Sprite elemental;
        public Sprite boss;
        public Sprite inferno;

        public bool IsComplete =>
            windowMain != null &&
            cardWood != null &&
            btnPrimaryNormal != null &&
            btnSecondaryNormal != null &&
            btnDangerNormal != null;
    }
}
