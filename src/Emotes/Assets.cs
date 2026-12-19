using System.Reflection;
using Godot;
using MegaCrit.Sts2.Core.Logging;

namespace EmoteWheel.Emotes;

/// <summary>
/// Pictures from anywhere a mod keeps them: an imported texture (res://...png with its .import), a plain image file packed
/// as it is (decoded off the main thread, with mipmaps so it shrinks cleanly onto the wheel), or a picture embedded in a
/// mod's dll ("asm:AssemblyName:Resource.Name.png"). A picture still decoding reads as null; ask again next frame.
/// </summary>
internal static class Assets
{
    public const string AssemblyPrefix = "asm:";

    private static readonly Dictionary<string, Texture2D?> Loaded = new();
    private static readonly HashSet<string> Pending = new();

    /// <summary>Reads from the game's packs one at a time: the pack reader isn't safe to use from two threads at once.</summary>
    private static readonly object PackLock = new();

    public static Texture2D? Texture(string path)
    {
        if (Loaded.TryGetValue(path, out Texture2D? done))
        {
            return done;
        }
        if (Pending.Contains(path))
        {
            return null;
        }
        if (!path.StartsWith(AssemblyPrefix, StringComparison.Ordinal) && ResourceLoader.Exists(path))
        {
            Texture2D? tex = null;
            try
            {
                tex = ResourceLoader.Load<Texture2D>(path);
            }
            catch (Exception e)
            {
                Log.Warn($"{ModEntry.LogTag} {path} isn't an imported picture ({e.Message}).");
            }
            if (tex != null)
            {
                Loaded[path] = tex;
                return tex;
            }
            // not imported after all: read it as a plain file below
        }
        Pending.Add(path);
        Task.Run(() =>
        {
            Image? image = Decode(path);
            Callable.From(() =>
            {
                Pending.Remove(path);
                Loaded[path] = image == null ? null : ImageTexture.CreateFromImage(image);
            }).CallDeferred();
        });
        return null;
    }

    /// <summary>Whether a picture (or any file) is there to load.</summary>
    public static bool Exists(string path)
    {
        if (path.StartsWith(AssemblyPrefix, StringComparison.Ordinal))
        {
            return OpenEmbedded(path) is { } s && Dispose(s);
        }
        lock (PackLock)
        {
            return ResourceLoader.Exists(path) || Godot.FileAccess.FileExists(path);
        }
    }

    private static bool Dispose(Stream s)
    {
        s.Dispose();
        return true;
    }

    public static byte[] Bytes(string path)
    {
        if (path.StartsWith(AssemblyPrefix, StringComparison.Ordinal))
        {
            using Stream? s = OpenEmbedded(path);
            if (s == null)
            {
                return Array.Empty<byte>();
            }
            using var mem = new MemoryStream();
            s.CopyTo(mem);
            return mem.ToArray();
        }
        lock (PackLock)
        {
            return Godot.FileAccess.FileExists(path) ? Godot.FileAccess.GetFileAsBytes(path) : Array.Empty<byte>();
        }
    }

    /// <summary>The first <paramref name="count"/> bytes of a packed file (fewer if it's shorter), without reading the rest.</summary>
    public static byte[] Head(string path, int count)
    {
        lock (PackLock)
        {
            using Godot.FileAccess? f = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Read);
            return f == null ? Array.Empty<byte>() : f.GetBuffer(count);
        }
    }

    public static string Text(string path) => System.Text.Encoding.UTF8.GetString(Bytes(path));

    private static Image? Decode(string path)
    {
        try
        {
            byte[] bytes = Bytes(path);
            if (bytes.Length == 0)
            {
                Log.Warn($"{ModEntry.LogTag} No picture at {path}.");
                return null;
            }
            var image = new Image();
            string ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
            Error err = ext switch
            {
                ".webp" => image.LoadWebpFromBuffer(bytes),
                ".jpg" or ".jpeg" => image.LoadJpgFromBuffer(bytes),
                _ => image.LoadPngFromBuffer(bytes),
            };
            if (err != Error.Ok || image.IsEmpty())
            {
                Log.Warn($"{ModEntry.LogTag} {path} couldn't be read ({err}).");
                return null;
            }
            image.GenerateMipmaps();
            return image;
        }
        catch (Exception e)
        {
            Log.Warn($"{ModEntry.LogTag} {path} couldn't be read ({e.Message}).");
            return null;
        }
    }

    /// <summary>"asm:CznCore:CznCore.Ping.foo.png": a resource embedded in a loaded assembly.</summary>
    private static Stream? OpenEmbedded(string path)
    {
        string[] parts = path.Split(':', 3);
        if (parts.Length != 3)
        {
            return null;
        }
        Assembly? asm = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == parts[1]);
        try
        {
            return asm?.GetManifestResourceStream(parts[2]);
        }
        catch
        {
            return null;
        }
    }
}
