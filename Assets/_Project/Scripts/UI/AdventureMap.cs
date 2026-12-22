using System.Collections.Generic;
using PixelFrontier.Core;
using PixelFrontier.World;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PixelFrontier.UI
{
    /// <summary>Two projections of the same discovered graph. No world searches on refresh.</summary>
    public sealed class AdventureMap : MonoBehaviour
    {
        private static readonly Color Ink = new Color32(16, 18, 34, 248);
        private static readonly Color Gold = new Color32(255, 211, 116, 255);
        private static readonly Color Cyan = new Color32(80, 241, 255, 255);
        private static readonly Color Dim = new Color32(46, 49, 72, 255);
        private sealed class Cell
        {
            public AdventureRoom Room;
            public Image Tile, Rune, Symbol, Cache;
            public TextMeshProUGUI Label;
        }
        private readonly List<Cell> _cells = new();
        private readonly List<(Image line, int mask)> _links = new();
        private AdventureSession _session;
        private RectTransform _mini, _overlay, _map, _shop, _smallPlayer, _bigPlayer, _status;
        private TextMeshProUGUI _hint, _wallet, _warning, _progress, _receipt;
        private int _from;
        private bool Showing => _overlay != null && _overlay.gameObject.activeSelf;

        private static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = new Vector2(x - w * .5f, y - h * .5f);
            rt.anchorMax = new Vector2(x + w * .5f, y + h * .5f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        private static Image Panel(RectTransform rt, Color color, Sprite sprite = null)
        {
            var im = rt.gameObject.AddComponent<Image>();
            im.raycastTarget = false;
            im.color = color;
            im.sprite = sprite;
            im.preserveAspect = sprite != null;
            return im;
        }

        private static TextMeshProUGUI Label(Transform parent, string text, float x, float y, float w, float h, float size, Color color)
        {
            var label = Rect(parent, text, x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
            label.raycastTarget = false;
            label.text = text;
            label.fontSize = size;
            label.enableAutoSizing = true;
            label.fontSizeMin = 10;
            label.fontSizeMax = size;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.color = color;
            return label;
        }

        private static void Click(Image image, UnityEngine.Events.UnityAction action)
        {
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(action);
        }

        public void Build(AdventureSession session, RectTransform track)
        {
            _session = session;
            _mini = track;
            var canvas = track.GetComponentInParent<Canvas>(true).rootCanvas.transform;
            track.GetComponentInParent<MinimapHUD>(true)?.UseAdventureMap();
            var bg = track.GetComponent<Image>();
            bg.color = Ink;
            Click(bg, () => Open(-1));
            _smallPlayer = Projection(track, false);
            _status = Rect(canvas, "ExpeditionStatus", .5f, .803f, .32f, .044f);
            Panel(_status, new Color32(62, 20, 54, 238));
            _warning = Label(_status, "", .5f, .5f, .97f, .88f, 25, Gold);
            _overlay = Rect(canvas, "AdventureOverlay", .5f, .5f, 1, 1);
            _overlay.gameObject.SetActive(false);
            Panel(_overlay, new Color32(6, 8, 19, 226)).raycastTarget = true;
            var frame = Rect(_overlay, "Frame", .5f, .5f, .87f, .82f);
            Panel(frame, Gold);
            var body = Rect(frame, "Body", .5f, .5f, .996f, .993f);
            Panel(body, Ink);
            _map = Rect(body, "Map", .5f, .5f, 1, 1);
            Label(_map, "MAPA DE LA INCURSIÓN", .23f, .91f, .40f, .08f, 42, Gold);
            _progress = Label(_map, "", .635f, .91f, .35f, .07f, 28, Cyan);
            var field = Rect(_map, "Routes", .53f, .51f, .90f, .64f);
            _bigPlayer = Projection(field, true);
            _hint = Label(_map, "", .5f, .085f, .92f, .09f, 29, Color.white);
            _shop = Rect(body, "Shop", .5f, .5f, 1, 1);
            Label(_shop, "MERCADER ERRANTE", .25f, .91f, .42f, .08f, 42, Gold);
            _wallet = Label(_shop, "", .65f, .91f, .32f, .07f, 30, Cyan);
            Panel(Rect(_shop, "Merchant", .205f, .5f, .25f, .55f), Color.white, session.Kit.merchant);
            _receipt = Label(_shop, "Elige un artículo", .625f, .13f, .54f, .08f, 28, Gold);
            var items = new[] { session.Kit.potion, session.Kit.energy, session.Kit.shopKey };
            string[] names = { "Poción de salud", "Poción de energía", "Llave de plata" };
            int[] prices = { 30, 40, 120 };
            for (int i = 0; i < items.Length; i++)
            {
                int slot = i;
                var buy = Panel(Rect(_shop, names[i], .625f, .69f - .19f * i, .54f, .15f), Dim);
                Label(buy.transform, names[i], .33f, .5f, .58f, .78f, 35, Color.white);
                Label(buy.transform, prices[i] + " oro", .82f, .5f, .29f, .78f, 32, Gold);
                Click(buy, () => _receipt.text = session.Buy(items[slot], prices[slot]));
            }
            var close = Panel(Rect(body, "Close", .91f, .91f, .12f, .095f), Dim);
            Label(close.transform, "Cerrar", .5f, .5f, .89f, .85f, 28, Color.white);
            Click(close, Close);
            Refresh();
        }

        private static Vector2 Center(AdventureRoom room) => new((room.Column + .5f) / 7, .5f + room.Level * .32f);

        private RectTransform Projection(RectTransform field, bool big)
        {
            if (big)
            {
                Label(field, "ALTA", .07f, .82f, .13f, .08f, 24, Gold);
                Label(field, "CAVERNA", .07f, .18f, .13f, .08f, 24, Gold);
            }
            foreach (var room in _session.Graph.Rooms)
            {
                var p = Center(room);
                foreach (var other in room.Neighbors)
                {
                    if (other.Id <= room.Id) continue;
                    var q = Center(other);
                    var node = Rect(field, "Passage", (p.x+q.x)*.5f, (p.y+q.y)*.5f,
                        p.x == q.x ? .006f : Mathf.Abs(q.x-p.x), p.y == q.y ? .022f : Mathf.Abs(q.y-p.y));
                    _links.Add((Panel(node, Gold), (1<<room.Id) | (1<<other.Id)));
                }
            }
            foreach (var room in _session.Graph.Rooms)
            {
                Vector2 p = Center(room);
                var rt = Rect(field, room.Kind.ToString(), p.x, p.y, .119f, .237f);
                var cell = new Cell { Room = room, Tile = Panel(rt, Dim) };
                cell.Symbol = Panel(Rect(rt, "Marker", .5f, big ? .66f : .5f, .55f, big ? .53f : .88f), Color.white);
                cell.Rune = Panel(Rect(rt, "Rune", .19f, .69f, .32f, .53f), Color.white, _session.Kit.runeOn);
                cell.Cache = Panel(Rect(rt, "Cache", .81f, .68f, .28f, .45f), Color.white, _session.Kit.chestIcon);
                if (big)
                {
                    cell.Label = Label(rt, "?", .5f, .205f, .96f, .32f, 24, Color.white);
                    if (room.Rune) Click(cell.Tile, () => Travel(room.Id));
                }
                _cells.Add(cell);
            }
            var player = Rect(field, "Player", .5f, .5f, .03f, .08f);
            player.sizeDelta = Vector2.one * (big ? 22 : 10);
            Panel(player, Cyan, _session.Kit.dot);
            return player;
        }

        private (string title, Sprite symbol) Legend(AdventureRoom r)
        {
            var kit = _session.Kit;
            return r.Kind switch
            {
                RoomKind.Guardian => _session.Has(AdventureFlag.Key) ? ("Guardián vencido", null) : ("Llave", kit.key),
                RoomKind.Vault => (_session.Has(AdventureFlag.Vault) ? "Bóveda abierta" : "Bóveda", kit.vault),
                RoomKind.Trial => (_session.Has(AdventureFlag.TrialWon) ? "Superado" : "Desafío", kit.altar),
                RoomKind.Curse => _session.Has(AdventureFlag.Curse) ? ("Cofre abierto", null) : ("Maldito", kit.skullChest),
                RoomKind.Merchant => ("Mercader", kit.merchant),
                RoomKind.Shrine => ("Santuario", kit.shrineIcon),
                RoomKind.Boss => (_session.Has(AdventureFlag.Victory) ? "Salida" : "Jefe", kit.bossIcon),
                RoomKind.Antechamber => ("Antesala", kit.direction),
                RoomKind.Entry => ("Entrada", kit.direction),
                RoomKind.Secret => (_session.IsLocked(r.Id) ? "Galería" : "Secreto", null),
                RoomKind.Mine => ("Veta rica", null),
                RoomKind.Crossing => ("Paso", null),
                _ => ("Guardia", null)
            };
        }

        public void Refresh()
        {
            foreach (var link in _links) link.line.enabled = (_session.Visited & link.mask) != 0;
            int count = 0;
            foreach (var cell in _cells)
            {
                var room = cell.Room;
                int bit = 1 << room.Id;
                bool seen = (_session.Visited & bit) != 0;
                bool active = (_session.ActiveRunes & bit) != 0;
                var info = Legend(room);
                cell.Tile.color = !seen ? Dim : active ? new Color32(24,105,116,255) : new Color32(82,71,105,255);
                cell.Symbol.sprite = info.symbol;
                cell.Symbol.enabled = seen && info.symbol != null;
                cell.Rune.enabled = active;
                cell.Cache.enabled = seen && (_session.ChestRooms & bit) != 0;
                if (cell.Label != null)
                {
                    if (seen) count++;
                    cell.Label.text = seen ? info.title : "?";
                }
            }
            _progress.text = $"{count} / {_session.Graph.Rooms.Count} salas" + (_session.Has(AdventureFlag.Key) ? "   ·   Llave" : "");
            _wallet.text = $"{GameManager.Instance?.CurrentSaveData?.gold ?? 0} oro";
            _status.gameObject.SetActive(_session.CurseLeft > 0 || _session.WaveLeft > 0);
            _warning.text = (_session.CurseLeft > 0 ? $"Maldición ×2 · {_session.CurseLeft} bajas" : "") +
                (_session.WaveLeft > 0 ? $"   Desafío · {_session.WaveLeft} vivos" : "");
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.mKey.wasPressedThisFrame)
            {
                if (Showing) Close();
                else if (!CoopRuntimeBridge.IsLocalInputPaused) Open(-1);
            }
            var player = EntityRegistry.GetPlayerTransform();
            if (player == null) return;
            var p = player.position;
            var point = new Vector2(Mathf.InverseLerp(AdventureGraph.Start, AdventureGraph.End, p.x),
                Mathf.Clamp(.5f + p.y * .32f / AdventureGraph.Rise, .05f, .95f));
            if (_mini.gameObject.activeInHierarchy) _smallPlayer.anchorMin = _smallPlayer.anchorMax = point;
            if (Showing) _bigPlayer.anchorMin = _bigPlayer.anchorMax = point;
        }

        public void Open(int from)
        {
            if (!Show(false)) return;
            _from = from;
            if (_from < 0)
            {
                var player = EntityRegistry.GetPlayerTransform();
                foreach (var rune in _session.Runes)
                    if (player != null && (_session.ActiveRunes & (1<<rune.Key)) != 0 &&
                        Vector2.Distance(player.position, rune.Value) < 2.6f) _from = rune.Key;
            }
            _hint.text = _from < 0 ? "Acércate a una runa para viajar  ·  Las salas oscuras están sin explorar" :
                "Toca otra sala turquesa para viajar a su runa";
        }

        private void Travel(int id)
        {
            if (_session.Travel(_from, id)) Close();
            else _hint.text = "Necesitas estar junto a una runa y elegir otra ya activada";
        }

        public void Shop()
        {
            if (Show(true)) _receipt.text = "Elige un artículo";
        }

        private bool Show(bool shop)
        {
            if (Showing || CoopRuntimeBridge.IsLocalInputPaused || Time.timeScale <= 0) return false;
            _map.gameObject.SetActive(!shop);
            _shop.gameObject.SetActive(shop);
            _overlay.SetAsLastSibling();
            if (UIModalManager.Instance == null) UIModalManager.SetStandalonePause(true);
            UIModalManager.OpenPanel(_overlay.gameObject);
            Refresh();
            return true;
        }

        internal void Close()
        {
            if (!Showing) return;
            if (UIModalManager.Instance != null) UIModalManager.Instance.CloseModal(_overlay.gameObject);
            else { _overlay.gameObject.SetActive(false); UIModalManager.SetStandalonePause(false); }
        }

        private void OnDisable() => Close();
    }
}
