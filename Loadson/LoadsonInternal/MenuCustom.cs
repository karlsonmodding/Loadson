#if !LoadsonAPI
using LoadsonAPI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LoadsonInternal
{
    public static class MenuCustom
    {
        public static void _scene()
        {
            GameObject ScrollView = UnityEngine.Object.Instantiate(GameObject.Find("/UI").transform.Find("About").Find("SteamBtn").gameObject);
            UnityEngine.Object.Destroy(ScrollView.GetComponent<Button>());
            ScrollView.transform.parent = GameObject.Find("/UI/Menu").transform;
            ScrollView.transform.localPosition = new Vector3(200, -10, -41);
            ScrollView.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
            ScrollView.transform.localScale = new Vector3(0.2069f, 0.4553f, 0.5f);
            ScrollView.name = "ScrollView";
            ScrollView.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.4f);
            ScrollRect sr = ScrollView.AddComponent<ScrollRect>();

            GameObject ScrollContainer = new GameObject("ScrollContainer");
            ScrollContainer.transform.parent = ScrollView.transform;
            ScrollContainer.transform.localPosition = new Vector3(0, 0, 0);
            ScrollContainer.transform.rotation = Quaternion.Euler(0, 0, 0);
            ScrollContainer.transform.localScale = new Vector3(1f, 1f, 1f);

            sr.content = ScrollContainer.AddComponent<RectTransform>();
            sr.horizontal = false;
            sr.content.localScale = new Vector3(0.85f, 1f, 1f);
            sr.scrollSensitivity = 20f;
            ScrollView.AddComponent<Mask>();
            RenderButtons();
        }

        public static MenuEntry.Menu mainmenu = new MenuEntry.Menu("");
        private static MenuEntry.Menu selectedMenu = mainmenu;
        public static void EnterMenu(MenuEntry.Menu menu)
        {
            selectedMenu = menu;
            //RenderButtons(); -- this is called by the button click handler
        }

        public static void RenderButtons()
        {
            var container = GameObject.Find("/UI/Menu/ScrollView/ScrollContainer");
            if (container == null)
                return;
            int i = 0;
            for (; i < container.transform.childCount; i++)
                UnityEngine.Object.Destroy(container.transform.GetChild(i).gameObject);

            int count = selectedMenu.children.Count;
            i = 0;
            if (selectedMenu.parent != null)
            {
                count++;
                _UIHelper.InterceptButton(CreateButton(container, 50f * count, "Back"), () => { EnterMenu(selectedMenu.parent); RenderButtons(); });
                i = 1;
            }
            foreach (var entry in selectedMenu.children)
            {
                _UIHelper.InterceptButton(CreateButton(container, 50f * count - 100f * i++, entry.name), () => { ModLoader.SafeCall(entry.onClick); RenderButtons(); });
            }
            GameObject.Find("/UI/Menu/ScrollView").GetComponent<ScrollRect>().content.sizeDelta = new Vector2(1000, 100 + 100 * count);
        }

        static Button CreateButton(GameObject container, float y, string text)
        {
            GameObject btn = UnityEngine.Object.Instantiate(GameObject.Find("/UI/Menu/Options"));
            btn.transform.parent = container.transform;
            btn.transform.localPosition = new Vector3(-170, y, 0f);
            btn.transform.rotation = Quaternion.Euler(0, 0, 0);
            btn.transform.localScale = new Vector3(5.6f, 2.1f, 2.1f);
            ((TextMeshProUGUI)btn.GetComponent<Button>().targetGraphic).enableWordWrapping = false;
            ((TextMeshProUGUI)btn.GetComponent<Button>().targetGraphic).text = text;
            return btn.GetComponent<Button>();
        }
    }
}
#endif