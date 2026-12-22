using PixelFrontier.Pets;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PixelFrontier.UI
{
    internal sealed class PetCardView
    {
        private readonly Image _portrait, _xp, _affinity, _activeTag, _selection;
        private readonly TextMeshProUGUI _name, _level, _bond;
        private readonly Outline _rim;

        public PetCardView(Button button, Image icon = null, TextMeshProUGUI label = null)
        {
            var root = button.transform;
            if (button.TryGetComponent<HorizontalLayoutGroup>(out var layout)) layout.enabled = false;
            button.transition = Selectable.Transition.ColorTint;
            UIStyleToolkit.ApplyPanelSurface(button.image, UIStyleToolkit.PanelSurface.CardWood);
            _rim = button.GetComponent<Outline>() ?? button.gameObject.AddComponent<Outline>();
            _rim.effectDistance = new Vector2(2, -2);

            _portrait = icon != null ? icon : IconUI.Area(root, "PetIcon").gameObject.AddComponent<Image>();
            IconUI.SetArea(_portrait.rectTransform, .12f, .39f, .88f, .88f);
            _portrait.preserveAspect = true;
            _portrait.transform.SetAsFirstSibling();
            _portrait.raycastTarget = false;
            _name = label != null ? label : IconUI.Label(IconUI.Area(root, "Name"), 18);
            IconUI.SetArea(_name.rectTransform, .04f, .86f, .96f, .99f);
            _name.alignment = TextAlignmentOptions.Center;
            _name.enableAutoSizing = true;
            _name.fontSizeMin = 11;
            _name.fontStyle = FontStyles.Bold;
            _name.raycastTarget = false;

            _activeTag = Block(root, "ActiveBadge", .04f, .68f, .33f, .82f, new Color32(18, 103, 68, 255));
            var tag = IconUI.Label(IconUI.Area(_activeTag.transform, "Active", inset: 1), 13, TextAlignmentOptions.Center);
            tag.text = "<b>ACTIVA</b>";
            tag.color = UIStyleToolkit.GoldHeaderText;
            _selection = Block(root, "Selection", .2f, .014f, .8f, .032f, new Color32(114, 216, 255, 255));
            _level = IconUI.Label(IconUI.Area(root, "Level", .08f, .27f, .92f, .39f), 16);
            _bond = IconUI.Label(IconUI.Area(root, "Affinity", .08f, .105f, .92f, .225f), 16);
            _xp = Meter(root, .23f, new Color32(87, 199, 251, 255));
            _affinity = Meter(root, .063f, new Color32(255, 151, 123, 255));
        }

        private static Image Block(Transform root, string name, float x, float y, float right, float top, Color color)
        {
            var image = IconUI.Area(root, name, x, y, right, top).gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.color = color;
            return image;
        }

        private static Image Meter(Transform root, float y, Color color)
        {
            var track = Block(root, "Track", .08f, y, .92f, y + .035f, new Color32(29, 18, 25, 255));
            return Block(track.transform, "Fill", 0, 0, 1, 1, color);
        }

        public void Bind(OwnedPetState state, PetDataSO data, bool active, bool selected)
        {
            _portrait.sprite = data != null ? data.GetSpriteForLevel(state.Level) : null;
            _portrait.enabled = _portrait.sprite != null;
            _portrait.color = Color.white;
            _name.text = data != null ? data.GetNameForLevel(state.Level) : state.PetId;
            _name.color = selected || active ? UIStyleToolkit.GoldHeaderText : Color.white;
            _level.text = $"<b>Nv. {state.Level}</b>   {state.XP}/{state.XpToNextLevel} XP";
            _bond.text = $"Afinidad   {state.Affinity}/100";
            _xp.rectTransform.anchorMax = new Vector2(Mathf.Clamp01((float)state.XP / state.XpToNextLevel), 1);
            _affinity.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(state.Affinity / 100f), 1);
            _activeTag.gameObject.SetActive(active);
            _selection.gameObject.SetActive(selected);
            _rim.enabled = active || selected;
            _rim.effectColor = active ? new Color32(91, 235, 140, 255) : new Color32(114, 216, 255, 255);
        }
    }

    internal sealed class PetStatsView
    {
        private readonly RectTransform _root;
        private readonly TextMeshProUGUI _heading, _attack, _passive, _skill;

        public PetStatsView(RectTransform root, bool horizontal = false)
        {
            _root = root;
            var kit = UIStyleToolkit.GetKit();
            _heading = IconUI.Label(IconUI.Area(root, "PetName", .03f, horizontal ? .6f : .75f, .97f, 1),
                19, TextAlignmentOptions.Center);
            _heading.color = UIStyleToolkit.GoldHeaderText;
            _attack = Stat(0, kit?.sword, horizontal);
            _passive = Stat(1, kit?.shield, horizontal);
            _skill = Stat(2, kit?.star, horizontal);
        }

        private TextMeshProUGUI Stat(int index, Sprite icon, bool horizontal)
        {
            float x = horizontal ? .01f + index * .33f : .03f;
            float y = horizontal ? .03f : .505f - index * .23f;
            var area = IconUI.Area(_root, "Stat", x, y, x + (horizontal ? .32f : .94f), y + (horizontal ? .55f : .21f));
            var label = IconUI.Label(area, 17);
            IconUI.Leading(label, icon, 26);
            return label;
        }

        public void Bind(OwnedPetState state, PetDataSO data)
        {
            _root.gameObject.SetActive(state != null && data != null);
            if (state == null || data == null) return;
            int level = state.Level;
            string evo = data.IsEvolved(level) ? "Evolucionada" : $"Evoluciona en Nv. {data.evolveLevel}";
            _heading.text = $"<b>{data.GetNameForLevel(level)}</b> · {PetDataSO.GetRoleNameEs(data.role)} · {evo}";
            _attack.text = $"<b>ATK</b>  {data.GetAttackForLevel(level, state.Affinity)} cada {data.attackInterval:0.#} s";
            _passive.text = $"<b>Pasiva</b>  {data.GetPassiveSummaryForLevel(level, state.Affinity)}";
            _skill.text = $"<b>Habilidad</b>  {data.activeSkillNameEs} ({data.activeSkillCooldown:0.#} s)";
        }
    }
}
