using Raylib_cs;

namespace BINGO_MINUS.Mines
{
    //loads and unloads mines textures.
    public static class AssetManager
    {
        public static Texture2D Gem;
        public static Texture2D Bomb;

        public static void Init()
        {
            Gem = LoadTex("gem.png");
            Bomb = LoadTex("bomb.png");
            AudioManager.LoadEffects();
            BoardManager.Build();
        }

        public static void Unload()
        {
            Unload(Gem);
            Unload(Bomb);
        }

        private static void Unload(Texture2D t)
        {
            if (t.Id != 0) Raylib.UnloadTexture(t);
        }

        private static Texture2D LoadTex(string file)
        {
            string path = Resolve(file);
            if (!File.Exists(path)) return default;

            Texture2D t = Raylib.LoadTexture(path);
            Raylib.SetTextureFilter(t, TextureFilter.Bilinear);
            return t;
        }

        //looks next to the .exe first, then in the project folder.
        public static string Resolve(string relative)
        {
            string a = Path.Combine(AppContext.BaseDirectory, "scenes", "Minigames", "Mines", "assets", relative);
            if (File.Exists(a)) return a;
            string b = Path.Combine(Directory.GetCurrentDirectory(), "scenes", "Minigames", "Mines", "assets", relative);
            return File.Exists(b) ? b : a;
        }
    }
}
