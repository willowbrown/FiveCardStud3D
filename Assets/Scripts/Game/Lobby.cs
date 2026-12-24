using UnityEngine;
using UnityEngine.UI;

namespace Stud.Game
{
    /// <summary>The first screen: your name, your avatar, and whether to play alone, host or join.</summary>
    public sealed class Lobby
    {
        public readonly GameObject Panel;
        public readonly InputField Name, Address;
        public readonly Button Single, Host, Join, Cancel, Quit;
        public readonly Button[] Avatars = new Button[6];
        public readonly RawImage[] Faces = new RawImage[6];
        private readonly Text[] labels = new Text[6];
        public readonly Text Status;

        public Lobby(Hud hud)
        {
            var centre = new Vector2(0.5f, 0.5f);
            var panel = hud.Panel("Lobby", hud.Safe, centre, Vector2.zero, new Vector2(1320, 900));
            panel.color = new Color(0.04f, 0.05f, 0.08f, 0.93f);
            panel.raycastTarget = true;
            Panel = panel.gameObject;
            var root = panel.transform;

            var title = Text(hud, root, 0, 385, 90, 60, "Five Card Stud 3D");
            title.color = new Color(1f, 0.85f, 0.45f);

            // Left: who you are.
            Text(hud, root, -320, 305, 36, 28, "Your name");
            Name = hud.NewInput(root, centre, new Vector2(-320, 250), new Vector2(580, 72), "Type your name", 14);
            Text(hud, root, -320, 170, 36, 28, "Choose your avatar");
            for (int i = 0; i < 6; i++)
            {
                var spot = new Vector2(-320 + (i % 3 - 1) * 196, i < 3 ? 25 : -235);
                Avatars[i] = hud.NewButton("", centre, spot, new Vector2(184, 248), new Color(0.15f, 0.17f, 0.22f), 28, root);
                var picture = Hud.Rect("Face", Avatars[i].transform, centre, new Vector2(0, 18), new Vector2(168, 196));
                Faces[i] = picture.gameObject.AddComponent<RawImage>();
                Faces[i].raycastTarget = false;
                var label = Hud.Rect("Who", Avatars[i].transform, new Vector2(0.5f, 0), new Vector2(0, 4), new Vector2(176, 40));
                labels[i] = hud.Label(label, 28);
            }

            // Right: where to play.
            Single = hud.NewButton("Single player", centre, new Vector2(320, 230), new Vector2(580, 110), new Color(0.1f, 0.42f, 0.24f), 38, root);
            Host = hud.NewButton("Host an online table", centre, new Vector2(320, 100), new Vector2(580, 110), new Color(0.62f, 0.42f, 0.08f), 38, root);
            Text(hud, root, 320, -5, 36, 28, "Host's address (to join a table)");
            Address = hud.NewInput(root, centre, new Vector2(320, -60), new Vector2(580, 72), "e.g. 192.168.1.20", 80);
            Join = hud.NewButton("Join table", centre, new Vector2(320, -165), new Vector2(580, 110), new Color(0.12f, 0.28f, 0.55f), 38, root);
            Cancel = hud.NewButton("Cancel", centre, new Vector2(320, -165), new Vector2(580, 110), new Color(0.35f, 0.1f, 0.1f), 38, root);
            Cancel.gameObject.SetActive(false);
            Status = Text(hud, root, 320, -285, 100, 28, "");
            Quit = hud.NewButton("Quit", centre, new Vector2(520, -400), new Vector2(180, 64), new Color(0.35f, 0.1f, 0.1f), 26, root);
        }

        /// <summary>Highlights the picked avatar.</summary>
        public void Choose(int chosen)
        {
            for (int i = 0; i < 6; i++)
                Avatars[i].GetComponent<Image>().color = i == chosen ? new Color(0.85f, 0.62f, 0.12f) : new Color(0.15f, 0.17f, 0.22f);
        }

        public void SetName(int character, string name) => labels[character].text = name;
        public void Busy(bool busy)
        {
            Single.interactable = Host.interactable = !busy;
            foreach (var avatar in Avatars) avatar.interactable = !busy;
            Join.gameObject.SetActive(!busy);
            Cancel.gameObject.SetActive(busy);
        }

        private static Text Text(Hud hud, Transform parent, float x, float y, float height, int size, string value)
        {
            var holder = Hud.Rect("Line", parent, new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(580, height));
            var text = hud.Label(holder, size);
            text.text = value;
            return text;
        }
    }
}
