#if !LoadsonAPI
using LoadsonInternal;
#endif
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace LoadsonAPI
{
    public static class MenuEntry
    {
        // compatibility layer for old menu entry system

        /// <summary>
        /// [DEPRECATED] Use <see cref="AddEntry(MenuClickable)"/> instead. Create a custom menu category for your mod
        /// </summary>
        /// <param name="list">List containing of sub-menu entries: (name - to be displayed, action - on click)</param>
        /// <param name="display">[OPTIONAL] Display name of category</param>
        [Obsolete("Use AddEntry instead")]
        public static void AddMenuEntry(List<(string, Action)> list, string display = "")
        {
#if !LoadsonAPI
            string name = Assembly.GetCallingAssembly().GetName().Name;
            if (mod_menus.ContainsKey(name))
            {
                LoadsonInternal.Console.Log("<color=red>[MenuEntry Compatibility Layer] Tried adding category with id " + name + " but it already exists.</color>\n[MenuEntry Compatibility Layer] Please use the new API for creating custom menus");
                LoadsonInternal.Console.OpenConsole();
                return;
            }
            if (display == "") display = name;
            CreateMenu(name, list, display);
#endif
        }

#if !LoadsonAPI
        private static void CreateMenu(string name, List<(string, Action)> list, string display)
        {
            mod_menus[name] = new Menu(display);
            mod_menus[name].children = list.Select(entry => new MenuClickable(entry.Item1, entry.Item2)).ToList();
            AddEntry(mod_menus[name]);
        }
#endif

        /// <summary>
        /// [DEPRECATED] Use <see cref="AddEntry(MenuClickable)"/> instead. Change sub-menu entries
        /// </summary>
        /// <param name="list">List containing of sub-menu entries: (name - to be displayed, action - on click)</param>
        /// <param name="display">[OPTIONAL] Display name of category</param>
        [Obsolete("Use AddEntry instead")]
        public static void UpdateMenuEntry(List<(string, Action)> list, string display = "")
        {
#if !LoadsonAPI
            string name = Assembly.GetCallingAssembly().GetName().Name;
            if (display == "") display = name;
            if (!mod_menus.ContainsKey(name))
            {
                CreateMenu(name, list, display);
                return;
            }
            mod_menus[name].name = display;
            mod_menus[name].children = list.Select(entry => new MenuClickable(entry.Item1, entry.Item2)).ToList();
#endif
        }

        /// <summary>
        /// [DEPRECATED] Use <see cref="Menu.RemoveSelf()"/> instead. Removes your mod category from the custom menu
        /// </summary>
        [Obsolete("Use Menu::RemoveSelf instead")]
        public static void RemoveMenuEntry()
        {
#if !LoadsonAPI
            string name = Assembly.GetCallingAssembly().GetName().Name;
            if (!mod_menus.ContainsKey(name))
            {
                LoadsonInternal.Console.Log("<color=red>[MenuEntry Compatibility Layer] Tried removing category with id " + name + " but it doesn't exist.</color>\n[MenuEntry Compatibility Layer] Please use the new API for creating custom menus");
                LoadsonInternal.Console.OpenConsole();
                return;
            }
            mod_menus[name].RemoveSelf();
            mod_menus.Remove(name);
#endif
        }

#if !LoadsonAPI
        readonly static Dictionary<string, Menu> mod_menus = new Dictionary<string, Menu>();
#endif

        // new menu system

        /// <summary>
        /// Adds a menu entry as a child to the main menu.
        /// </summary>
        /// <param name="entry">The MenuClickable instance representing the menu to be created. Cannot be null.</param>
        public static void AddEntry(MenuClickable entry)
        {
#if !LoadsonAPI
            MenuCustom.mainmenu.AddChild(entry);
#endif
        }

        /// <summary>
        /// Represents a clickable menu item with an associated action to execute when selected.
        /// </summary>
        public class MenuClickable
        {
            public string name;
            public Action onClick;
            public MenuClickable(string name, Action onClick = null)
            {
#if !LoadsonAPI
                this.name = name;
                this.onClick = onClick;
#endif
            }
        }

        /// <summary>
        /// Represents a menu that can contain clickable menu items and submenus, supporting hierarchical menu
        /// structures.
        /// </summary>
        /// <remarks>A Menu can have a parent menu and a collection of child menu items or submenus.
        /// Selecting a menu typically triggers navigation to that menu. Use the children collection to add or remove
        /// menu items dynamically.</remarks>
        public class Menu : MenuClickable
        {
            public Menu(string name) : base(name)
            {
#if !LoadsonAPI
                onClick = () =>
                {
                    MenuCustom.EnterMenu(this);
                };
            }
            public Menu parent;
            public List<MenuClickable> children = new List<MenuClickable>();
#else
            }
#endif
            public void AddChild(MenuClickable entry)
            {
#if !LoadsonAPI
                children.Add(entry);
                if (entry is Menu menu)
                    menu.parent = this;
#endif
            }

            public void RemoveSelf()
            {
#if !LoadsonAPI
                parent?.children.Remove(this);
#endif
            }
        }
    }
}
