using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using Stud.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using Random = UnityEngine.Random;

namespace Stud.Game
{
    /// <summary>
    /// The screen: the lobby, the 3D table and its animation. The game itself arrives as messages,
    /// from a table run here (single player or host) or from someone else's over the network.
    /// Seat 0 on screen is always you.
    /// </summary>
    public class PokerApp : MonoBehaviour
    {
        private const float CardW = 0.135f, CardD = 0.19f, Spacing = 0.098f;

        private GameAssets assets;
        private Stage stage;
        private Hud hud;
        private Lobby lobby;
        private Sounds sounds;
        private Camera view;
        private Transform table;

        private TableSession session;   // single player and host
        private NetHost host;
        private NetClient client;       // joined someone else's table
        private bool greeted;
        private readonly Queue<Msg> inbox = new Queue<Msg>();
        private Coroutine playing;
        private bool inGame;

        private readonly AvatarActor[] actors = new AvatarActor[6];
        private readonly int[] who = new int[6];
        private readonly string[] names = new string[6];
        private readonly bool[] person = new bool[6];
        private readonly bool[] folded = new bool[6];
        private readonly List<GameObject>[] cards = new List<GameObject>[6];
        private readonly List<GameObject>[] bets = new List<GameObject>[6];
        private readonly List<GameObject> pot = new List<GameObject>();
        private readonly List<Card> mine = new List<Card>();
        private readonly int[] shownChips = new int[6];
        private readonly string[] status = new string[6];
        private readonly int[] betShown = new int[6];
        private int potShown, turn = -1, viewMode, you;
        private bool handRunning, autoplay, dealRequested;
        private ActionType? choice;
        private Mesh cardMesh, chipMesh;
        private Material backMaterial;
        private Material[] chipMaterials;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot() => new GameObject("PokerApp").AddComponent<PokerApp>();

        private void Start()
        {
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            assets = Resources.Load<GameAssets>("GameAssets");

            table = new GameObject("Table").transform;
            stage = new Stage(assets);
            stage.Build(table);

            view = Camera.main;
            if (view == null) view = new GameObject("Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = new Color(0.03f, 0.03f, 0.05f);
            view.nearClipPlane = 0.05f;

            hud = new Hud();
            lobby = new Lobby(hud);
            sounds = new Sounds(gameObject);
            cardMesh = Stage.Quad(CardW, CardD);
            chipMesh = Stage.Disc(0.032f, 0.008f);
            backMaterial = stage.Paint(Color.white, 0.35f, 0, Art.CardBack(), true);
            Color32[] colours = { new Color32(190, 30, 45, 255), new Color32(24, 100, 60, 255), new Color32(30, 30, 36, 255), new Color32(40, 70, 160, 255) };
            chipMaterials = Array.ConvertAll(colours, c => stage.Paint(Color.white, 0.4f, 0, Art.ChipTop(c)));

            for (int i = 0; i < 6; i++)
            {
                cards[i] = new List<GameObject>();
                bets[i] = new List<GameObject>();
                names[i] = status[i] = "";
                who[i] = -1;
            }
            SeatPreview();

            lobby.Name.text = PlayerPrefs.GetString("name", "");
            lobby.Address.text = PlayerPrefs.GetString("address", "");
            lobby.Single.onClick.AddListener(() => StartTable(false));
            lobby.Host.onClick.AddListener(() => StartTable(true));
            lobby.Join.onClick.AddListener(JoinTable);
            lobby.Cancel.onClick.AddListener(() => ToLobby(""));
            for (int i = 0; i < 6; i++)
            {
                int pick = i;
                lobby.SetName(i, assets.characters[i].displayName);
                lobby.Avatars[i].onClick.AddListener(() => ChooseCharacter(pick));
            }
            lobby.Choose(Character);
            StartCoroutine(Portraits());
            lobby.Quit.onClick.AddListener(Application.Quit);
            if (Application.platform == RuntimePlatform.IPhonePlayer) lobby.Quit.gameObject.SetActive(false);

            hud.Fold.onClick.AddListener(() => choice = ActionType.Fold);
            hud.Call.onClick.AddListener(() => choice = ActionType.CheckCall);
            hud.Raise.onClick.AddListener(() => choice = ActionType.BetRaise);
            hud.Deal.onClick.AddListener(() => dealRequested = true);
            hud.Menu.onClick.AddListener(() => ToLobby(""));
            hud.View.onClick.AddListener(() => { viewMode = (viewMode + 1) % 2; ApplyView(); });
            hud.Sound.onClick.AddListener(() =>
            {
                sounds.Muted = !sounds.Muted;
                Hud.Caption(hud.Sound, sounds.Muted ? "Sound off" : "Sound on");
            });

            ToLobby("");
            RunCommandLine();
        }

        // ---------------------------------------------------------------- lobby

        private bool ReadName(out string name)
        {
            name = TableSession.CleanName(lobby.Name.text);
            if (lobby.Name.text.Trim().Length == 0)
            {
                lobby.Status.text = "Please type your name first.";
                return false;
            }
            PlayerPrefs.SetString("name", name);
            PlayerPrefs.Save();
            return true;
        }

        private void StartTable(bool online)
        {
            if (!ReadName(out var name)) return;
            string address = "";
            if (online)
            {
                try { host = new NetHost(); }
                catch (SocketException)
                {
                    lobby.Status.text = "Could not open the table. Is another one already running on this device?";
                    return;
                }
                var found = NetHost.LocalAddresses();
                address = found.Count > 0 ? "Others join at " + string.Join(" or ", found) : "Hosting on port " + NetHost.DefaultPort;
            }

            var botNames = new string[assets.characters.Length];
            for (int i = 0; i < botNames.Length; i++) botNames[i] = assets.characters[i].displayName;
            session = new TableSession(name, Character, PlayerPrefs.GetInt("chips", StudGame.StartingChips), botNames, new System.Random());
            session.Send += (connection, msg) =>
            {
                if (connection == TableSession.HostConnection) inbox.Enqueue(msg);
                else
                {
                    host?.Send(connection, JsonUtility.ToJson(msg));
                    if (msg.Type == "reject") host?.Close(connection);
                }
            };
            Enter();
            session.Open();
            hud.Info.text = address;
            hud.Info.transform.parent.gameObject.SetActive(online);
            Say(online ? "Table open. Deal when you are ready; bots hold the empty seats." : "Press Deal to begin.");
        }

        private void JoinTable()
        {
            if (!ReadName(out _)) return;
            string address = lobby.Address.text.Trim();
            if (address.Length == 0)
            {
                lobby.Status.text = "Type the address shown on the host's screen.";
                return;
            }
            PlayerPrefs.SetString("address", address);
            client = new NetClient(address);
            greeted = false;
            lobby.Busy(true);
            lobby.Status.text = "Connecting...";
        }

        private void Enter()
        {
            inGame = true;
            you = 0;
            lobby.Panel.SetActive(false);
            SetGameControls(true);
            Clear();
            playing = StartCoroutine(Play());
        }

        private void ToLobby(string message)
        {
            if (playing != null) StopCoroutine(playing);
            playing = null;
            host?.Dispose();
            client?.Dispose();
            host = null;
            client = null;
            session = null;
            inbox.Clear();
            inGame = false;
            handRunning = false;
            dealRequested = false;
            Clear();
            SetGameControls(false);
            lobby.Panel.SetActive(true);
            lobby.Busy(false);
            lobby.Status.text = message;
        }

        private void SetGameControls(bool show)
        {
            hud.Message.transform.parent.gameObject.SetActive(show);
            hud.Pot.transform.parent.gameObject.SetActive(show);
            hud.Info.transform.parent.gameObject.SetActive(false);
            foreach (var button in new[] { hud.Menu, hud.View, hud.Sound, hud.Rules }) button.gameObject.SetActive(show);
            foreach (var plate in hud.Plates) plate.Root.gameObject.SetActive(show);
            hud.ShowActions(false);
            hud.Deal.gameObject.SetActive(false);
            hud.RulesPanel.SetActive(false);
            if (!show) hud.HideMine();
        }

        // ---------------------------------------------------------------- people and camera

        private int Character => Mathf.Clamp(PlayerPrefs.GetInt("character", 0), 0, assets.characters.Length - 1);

        private void SeatPreview()
        {
            int chosen = Character, next = 0;
            Sit(0, chosen);
            for (int i = 1; i < 6; i++)
            {
                if (next == chosen) next++;
                Sit(i, next++);
            }
        }

        private void ChooseCharacter(int character)
        {
            PlayerPrefs.SetInt("character", character);
            PlayerPrefs.Save();
            lobby.Choose(character);
            SeatPreview();
        }

        /// <summary>Photographs each person's face for the lobby, well out of sight below the floor.</summary>
        private IEnumerator Portraits()
        {
            var studio = new GameObject("Studio").transform;
            var shots = new List<(Camera camera, Animator animator)>();
            for (int i = 0; i < assets.characters.Length && i < 6; i++)
            {
                var at = new Vector3(i * 4, -20, 0);
                var model = Instantiate(assets.characters[i].prefab, at, Quaternion.identity, studio);
                var camera = new GameObject("Portrait camera").AddComponent<Camera>();
                camera.transform.SetParent(studio);
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.16f, 0.2f, 0.27f);
                camera.fieldOfView = 22;
                camera.nearClipPlane = 0.05f;
                camera.farClipPlane = 3;
                camera.targetTexture = new RenderTexture(256, 300, 24) { antiAliasing = 4 };
                lobby.Faces[i].texture = camera.targetTexture;
                var lamp = new GameObject("Portrait lamp").AddComponent<Light>();
                lamp.transform.SetParent(studio);
                lamp.transform.position = at + new Vector3(0.5f, 1.6f, 1.2f);
                lamp.type = LightType.Point;
                lamp.range = 3;
                lamp.intensity = 2.2f;
                lamp.color = new Color(1f, 0.94f, 0.86f);
                shots.Add((camera, model.GetComponentInChildren<Animator>()));
            }
            yield return null;
            foreach (var (camera, animator) in shots)
            {
                var head = animator.GetBoneTransform(HumanBodyBones.Head);
                var centre = head.position + Vector3.up * 0.04f;
                camera.transform.position = centre + animator.transform.forward * 1.15f;
                camera.transform.LookAt(centre);
            }
            yield return null;
            yield return null;
            // The pictures stay in their textures; the models and cameras are no longer needed.
            foreach (var (camera, _) in shots) camera.targetTexture = null;
            Destroy(studio.gameObject);
        }
        private void Sit(int seat, int character)
        {
            character = Mathf.Clamp(character, 0, assets.characters.Length - 1);
            if (who[seat] == character && actors[seat] != null) return;
            who[seat] = character;
            if (actors[seat] != null)
            {
                actors[seat].gameObject.SetActive(false);
                Destroy(actors[seat].gameObject);
            }
            var entry = assets.characters[character];
            var spot = Stage.Seats[seat];
            var root = Instantiate(entry.prefab, spot, Quaternion.LookRotation(-spot.normalized));
            root.name = entry.displayName;
            actors[seat] = root.AddComponent<AvatarActor>();
            actors[seat].Setup(entry.female ? assets.femaleClips : assets.maleClips, spot);
            if (seat == 0) ApplyView();
        }

        private void ApplyView()
        {
            bool seated = viewMode == 1 && inGame;
            foreach (var r in actors[0].GetComponentsInChildren<Renderer>()) r.enabled = !seated;
        }

        private void MoveCamera()
        {
            bool seated = viewMode == 1 && inGame;
            Vector3 position = seated ? new Vector3(0, 1.78f, -2.02f) : new Vector3(0, 2.95f, -2.5f);
            Vector3 target = seated ? new Vector3(0, 0.82f, 0.2f) : new Vector3(0, 0.74f, -0.08f);
            float vertical = seated ? 64 : 47;

            // Narrow screens (tablets) need a taller field of view to keep the side seats visible.
            float wide = 16f / 9f, aspect = view.aspect;
            if (aspect < wide)
                vertical = 2 * Mathf.Atan(Mathf.Tan(vertical * Mathf.Deg2Rad / 2) * wide / aspect) * Mathf.Rad2Deg;

            float t = 1 - Mathf.Exp(-6 * Time.deltaTime);
            view.transform.position = Vector3.Lerp(view.transform.position, position, t);
            view.transform.rotation = Quaternion.Slerp(view.transform.rotation, Quaternion.LookRotation(target - position), t);
            view.fieldOfView = vertical;
        }

        // ---------------------------------------------------------------- network

        private void Network()
        {
            host?.Poll((id, text) =>
            {
                if (text == null)
                {
                    session.Leave(id);
                    return;
                }
                var msg = Parse(text);
                if (msg == null) return;
                if (msg.Type == "hello")
                {
                    if (msg.Amount != Msg.Protocol)
                    {
                        host.Send(id, JsonUtility.ToJson(new Msg { Type = "reject", Text = "That game is a different version." }));
                        host.Close(id);
                    }
                    else session.Join(id, msg.Text, msg.Character);
                }
                else if (msg.Type == "act") session.Act(id, (ActionType)msg.Amount);
            });

            if (client == null) return;
            if (client.Connected && !greeted)
            {
                greeted = true;
                client.Send(JsonUtility.ToJson(new Msg
                {
                    Type = "hello", Amount = Msg.Protocol, Character = Character, Text = TableSession.CleanName(lobby.Name.text)
                }));
            }
            while (client != null && client.TryReceive(out var line))
            {
                var msg = Parse(line);
                if (msg == null) continue;
                if (msg.Type == "reject")
                {
                    ToLobby(msg.Text);
                    return;
                }
                if (!inGame)
                {
                    if (msg.Type != "table") continue;
                    Enter();
                }
                inbox.Enqueue(msg);
            }
            if (client != null && client.Lost)
                ToLobby(inGame ? "The connection to the table was lost." : "Could not reach that table. Check the address.");
        }

        private static Msg Parse(string text)
        {
            try { return JsonUtility.FromJson<Msg>(text); }
            catch (ArgumentException) { return null; }
        }

        // ---------------------------------------------------------------- playing the messages

        private int Local(int seat) => ((seat - you) % 6 + 6) % 6;

        private IEnumerator Play()
        {
            while (true)
            {
                while (inbox.Count == 0) yield return null;
                var msg = inbox.Dequeue();
                int seat = msg.Seat >= 0 && msg.Seat < 6 ? Local(msg.Seat) : -1;
                bool needsSeat = msg.Type != "table" && msg.Type != "handstart" && msg.Type != "street"
                                 && msg.Type != "note" && msg.Type != "handover";
                if (needsSeat && seat < 0) continue;

                switch (msg.Type)
                {
                    case "table":
                        Seating(msg);
                        break;
                    case "handstart":
                        Clear();
                        handRunning = true;
                        break;
                    case "note":
                        Say(msg.Text);
                        break;
                    case "rebuy":
                        shownChips[seat] = msg.Amount;
                        Say(msg.Text);
                        yield return Wait(0.8f);
                        break;
                    case "ante":
                        shownChips[seat] -= msg.Amount;
                        potShown += msg.Amount;
                        Stack(pot, Stage.PotSpot, potShown);
                        sounds.Chip();
                        yield return Wait(0.07f);
                        break;
                    case "deal":
                        yield return DealCard(seat, msg);
                        break;
                    case "bringin":
                        Bet(seat, msg.Amount);
                        status[seat] = "Brings in " + msg.Amount;
                        Say(msg.Text);
                        yield return Wait(0.7f);
                        break;
                    case "turn":
                        yield return Turn(seat, msg);
                        break;
                    case "action":
                        yield return Acted(seat, msg);
                        break;
                    case "street":
                        yield return Wait(0.35f);
                        Collect();
                        for (int i = 0; i < 6; i++)
                            if (!folded[i]) status[i] = "";
                        yield return Wait(0.35f);
                        break;
                    case "reveal":
                        if (cards[seat].Count > 0 && Valid(msg.Card)) Face(cards[seat][0], Card.FromId(msg.Card), Color.white);
                        sounds.Card();
                        status[seat] = msg.Text;
                        yield return Wait(0.55f);
                        break;
                    case "win":
                        Collect();
                        shownChips[seat] += msg.Amount;
                        potShown = Mathf.Max(0, potShown - msg.Amount);
                        Stack(pot, Stage.PotSpot, potShown);
                        Stack(bets[seat], BetSpot(seat), msg.Amount);
                        actors[seat].Gesture();
                        sounds.Win();
                        status[seat] = "Wins " + msg.Amount;
                        Say(msg.Text);
                        yield return Wait(1.6f);
                        break;
                    case "handover":
                        turn = -1;
                        handRunning = false;
                        if (msg.Seats != null)
                            for (int i = 0; i < msg.Seats.Length && i < 6; i++) shownChips[Local(i)] = msg.Seats[i].Chips;
                        if (session != null)
                        {
                            PlayerPrefs.SetInt("chips", shownChips[0]);
                            PlayerPrefs.Save();
                        }
                        break;
                }
            }
        }

        private void Seating(Msg msg)
        {
            if (msg.Seats == null || msg.Seats.Length != 6 || msg.Seat < 0 || msg.Seat > 5) return;
            you = msg.Seat;
            for (int i = 0; i < 6; i++)
            {
                int local = Local(i);
                var info = msg.Seats[i];
                names[local] = info.Name;
                person[local] = info.Human;
                shownChips[local] = info.Chips;
                Sit(local, info.Character);
            }
        }

        private IEnumerator Turn(int seat, Msg msg)
        {
            turn = seat;
            if (seat != 0)
            {
                Say(names[seat] + (person[seat] ? "'s turn." : " is thinking..."));
                if (Random.value < 0.2f) actors[seat].Gesture(1);
                if (!person[seat]) yield return Wait(Random.Range(0.7f, 1.9f));
                yield break;
            }
            if (string.IsNullOrEmpty(msg.CallLabel)) yield break;

            hud.ShowActions(true, msg.CallLabel, msg.RaiseLabel, msg.CanFold, msg.CanRaise);
            Say("Your turn.");
            choice = null;
            float waited = 0;
            // Stop waiting if the table has moved on without us (time ran out).
            while (choice == null && !MovedOn())
            {
                if (autoplay && (waited += Time.deltaTime) > 1) choice = ActionType.CheckCall;
                yield return null;
            }
            hud.ShowActions(false);
            if (choice == null) yield break;
            if (session != null) session.Act(TableSession.HostConnection, choice.Value);
            else client?.Send(JsonUtility.ToJson(new Msg { Type = "act", Amount = (int)choice.Value }));
        }

        private bool MovedOn()
        {
            foreach (var m in inbox)
                if (m.Type != "note" && m.Type != "table") return true;
            return false;
        }

        private IEnumerator Acted(int seat, Msg msg)
        {
            status[seat] = msg.Text;
            Say(names[seat] + ": " + msg.Text);
            if (msg.Text == "Fold")
            {
                folded[seat] = true;
                sounds.Card();
                foreach (var card in cards[seat])
                {
                    SetMaterial(card, backMaterial);
                    card.transform.position = Vector3.Lerp(card.transform.position, Stage.PotSpot, 0.2f);
                    card.transform.localScale = Vector3.one * 0.7f;
                }
            }
            else
            {
                Bet(seat, msg.Amount);
                if (msg.Text.StartsWith("Raise") || msg.Text == "All in") actors[seat].Gesture(2);
            }
            yield return Wait(0.6f);
        }

        private static bool Valid(int card) => card >= 0 && card < 52;

        private IEnumerator DealCard(int seat, Msg msg)
        {
            int index = cards[seat].Count;
            if (index >= 5) yield break;
            var spot = Stage.CardSpots[seat] + new Vector3((index - 2) * Spacing, 0.004f + index * 0.0012f, 0);
            var card = Stage.Add(table, "Card", cardMesh, backMaterial);
            card.transform.position = Stage.DeckSpot;
            cards[seat].Add(card);
            sounds.Card();

            for (float t = 0; t < 1; t += Time.deltaTime / 0.14f)
            {
                card.transform.position = Vector3.Lerp(Stage.DeckSpot, spot, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.12f;
                card.transform.rotation = Quaternion.Euler(0, (1 - t) * 180, 0);
                yield return null;
            }
            card.transform.SetPositionAndRotation(spot, Quaternion.identity);

            // You may look at your own hole card; it is tinted to show nobody else can see it.
            if (Valid(msg.Card))
            {
                var value = Card.FromId(msg.Card);
                Face(card, value, msg.FaceUp ? Color.white : new Color(0.62f, 0.7f, 0.85f));
                if (seat == 0)
                {
                    mine.Add(value);
                    hud.ShowMine(mine, mine.Count);
                }
            }
        }

        private void Face(GameObject card, Card value, Color tint) =>
            SetMaterial(card, stage.Paint(tint, 0.3f, 0, Art.CardFace(value), true));

        private void SetMaterial(GameObject card, Material material)
        {
            var renderer = card.GetComponent<MeshRenderer>();
            if (renderer.sharedMaterial != backMaterial && renderer.sharedMaterial != material) Destroy(renderer.sharedMaterial);
            renderer.sharedMaterial = material;
        }

        private static Vector3 BetSpot(int seat) =>
            Vector3.Lerp(Stage.CardSpots[seat], Stage.PotSpot, seat == 0 ? 0.5f : seat == 3 ? 0.36f : 0.3f);

        private void Bet(int seat, int roundBet)
        {
            int added = roundBet - betShown[seat];
            if (added <= 0) return;
            betShown[seat] = roundBet;
            shownChips[seat] -= added;
            potShown += added;
            Stack(bets[seat], BetSpot(seat), roundBet);
            sounds.Chip();
        }

        /// <summary>Moves this round's bets into the middle.</summary>
        private void Collect()
        {
            for (int i = 0; i < 6; i++)
            {
                betShown[i] = 0;
                Stack(bets[i], BetSpot(i), 0);
            }
            Stack(pot, Stage.PotSpot, potShown);
        }

        private void Stack(List<GameObject> chips, Vector3 at, int amount)
        {
            foreach (var chip in chips) Destroy(chip);
            chips.Clear();
            int[] values = { 100, 25, 5, 1 };
            int[] colour = { 2, 1, 0, 3 };
            int column = 0;
            for (int v = 0; v < values.Length; v++)
            {
                int count = Mathf.Min(amount / values[v], 14);
                amount -= count * values[v];
                if (count == 0) continue;
                var offset = new Vector3((column % 3 - 1) * 0.072f, 0, column / 3 * 0.072f);
                for (int i = 0; i < count; i++)
                {
                    var chip = Stage.Add(table, "Chip", chipMesh, chipMaterials[colour[v]]);
                    chip.transform.position = at + offset + Vector3.up * (i * 0.0085f);
                    chip.transform.rotation = Quaternion.Euler(0, (i * 47 + v * 13) % 360, 0);
                    chips.Add(chip);
                }
                column++;
            }
        }

        private void Clear()
        {
            for (int i = 0; i < 6; i++)
            {
                foreach (var card in cards[i])
                {
                    SetMaterial(card, backMaterial);
                    Destroy(card);
                }
                cards[i].Clear();
                status[i] = "";
                folded[i] = false;
                betShown[i] = 0;
                Stack(bets[i], BetSpot(i), 0);
            }
            mine.Clear();
            potShown = 0;
            turn = -1;
            Stack(pot, Stage.PotSpot, 0);
            if (hud != null) hud.HideMine();
        }

        private void Say(string text) => hud.Message.text = text;

        private static WaitForSeconds Wait(float seconds) => new WaitForSeconds(seconds);

        // ---------------------------------------------------------------- every frame

        private void Update()
        {
            if (hud == null) return;
            Network();
            if (session != null)
            {
                session.Tick(Time.unscaledDeltaTime);
                bool canDeal = inGame && !handRunning && inbox.Count == 0 && !session.Game.HandInProgress;
                if (hud.Deal.gameObject.activeSelf != canDeal) hud.Deal.gameObject.SetActive(canDeal);
                if (canDeal && dealRequested) session.Deal();
                dealRequested = false;
            }

            var keys = Keyboard.current;
            if (keys == null || !inGame) return;
            if (hud.Fold.gameObject.activeSelf)
            {
                if (keys.fKey.wasPressedThisFrame && hud.Fold.interactable) choice = ActionType.Fold;
                if (keys.cKey.wasPressedThisFrame) choice = ActionType.CheckCall;
                if (keys.rKey.wasPressedThisFrame && hud.Raise.interactable) choice = ActionType.BetRaise;
            }
            if (keys.spaceKey.wasPressedThisFrame && hud.Deal.gameObject.activeSelf) dealRequested = true;
            if (keys.escapeKey.wasPressedThisFrame) hud.RulesPanel.SetActive(false);
        }

        private void LateUpdate()
        {
            if (hud == null) return;
            MoveCamera();
            hud.FitSafeArea();
            hud.Pot.text = "Pot  " + potShown;

            for (int i = 0; i < 6; i++)
            {
                // Everyone watches whoever is acting; the player to act looks at the cards.
                if (turn < 0) actors[i].LookAt = i % 2 == 0 ? view.transform.position : Stage.PotSpot;
                else if (turn == i) actors[i].LookAt = Stage.PotSpot;
                else actors[i].LookAt = actors[turn].HeadPosition;

                if (!inGame) continue;
                var plate = hud.Plates[i];
                plate.Title.text = names[i] + "  " + shownChips[i];
                plate.Status.text = status[i];
                plate.Back.color = turn == i ? new Color(0.45f, 0.33f, 0.05f, 0.92f)
                    : folded[i] ? new Color(0.04f, 0.05f, 0.08f, 0.45f) : new Color(0.04f, 0.05f, 0.08f, 0.78f);

                if (i == 0)
                {
                    plate.Root.anchorMin = plate.Root.anchorMax = new Vector2(0.5f, 0);
                    plate.Root.anchoredPosition = new Vector2(-140, 24);
                }
                else hud.Place(plate, view, actors[i].HeadPosition + Vector3.up * 0.2f);
            }
        }

        private void OnApplicationQuit()
        {
            host?.Dispose();
            client?.Dispose();
        }

        // ---------------------------------------------------------------- used to check builds

        // -shots <folder> [-name X] [-mode single|host|join] [-address A] [-wait seconds]
        private void RunCommandLine()
        {
            var args = Environment.GetCommandLineArgs();
            string Value(string key, string fallback)
            {
                int i = Array.IndexOf(args, key);
                return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback;
            }
            string folder = Value("-shots", null);
            if (folder != null)
                StartCoroutine(Capture(folder, Value("-mode", "single"), Value("-name", "Tester"),
                    Value("-address", "127.0.0.1"), float.Parse(Value("-wait", "1"))));
        }

        private IEnumerator Capture(string folder, string mode, string name, string address, float delay)
        {
            Directory.CreateDirectory(folder);
            yield return new WaitForSeconds(3);
            yield return Shot(folder, "1-lobby");
            lobby.Name.text = name;
            autoplay = true;
            if (mode == "join")
            {
                lobby.Address.text = address;
                yield return new WaitForSeconds(delay);
                JoinTable();
            }
            else
            {
                StartTable(mode == "host");
                yield return new WaitForSeconds(delay);
                dealRequested = true;
            }
            yield return new WaitForSeconds(12);
            yield return Shot(folder, "2-playing");
            viewMode = 1;
            ApplyView();
            yield return new WaitForSeconds(3);
            yield return Shot(folder, "3-seated");
            viewMode = 0;
            ApplyView();
            for (float t = 0; t < 30; t += Time.deltaTime)
            {
                if (session != null && !handRunning && !session.Game.HandInProgress && inbox.Count == 0 && t > 8) dealRequested = true;
                yield return null;
            }
            yield return Shot(folder, "4-later");
            if (mode == "host") yield return new WaitForSeconds(8);
            Application.Quit();
        }

        private static IEnumerator Shot(string folder, string name)
        {
            yield return new WaitForEndOfFrame();
            var texture = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), texture.EncodeToPNG());
            Destroy(texture);
        }
    }
}
