using System;
using System.Collections.Generic;
using UnityEngine;

namespace HienaDev.DevTools
{
    /// <summary>
    /// A painting made with the Face Painter: which model it is for, the pictures it uses, the pieces (faces of the model,
    /// each placed over a part of a picture), the spots you kept, and how to bake it. Saved as an asset, so it can be
    /// opened again, changed and baked again (or baked into random variations).
    /// </summary>
    public class FacePainterSet : ScriptableObject
    {
        public GameObject model;                                       // the prefab or model asset it was made from (empty for scene-only objects)
        public List<FacePainterPart> parts = new List<FacePainterPart>();
        public List<Texture2D> pictures = new List<Texture2D>();
        public List<FacePainterSpot> spots = new List<FacePainterSpot>();
        public List<FacePainterPiece> pieces = new List<FacePainterPiece>();
        public FacePainterBakeSettings bake = new FacePainterBakeSettings();
        public FacePainterRandom random = new FacePainterRandom();

        // what the last bake made
        public Texture2D bakedTexture; public Material bakedMaterial; public List<Mesh> bakedMeshes = new List<Mesh>();
        public bool bakedNewUVs;
        public List<Texture2D> bakedTextures = new List<Texture2D>();
        public List<Material> bakedFrom = new List<Material>(), bakedTo = new List<Material>(); // your materials, and the painted copies of them

        public FacePainterPiece PieceOf(int part, int tri)
        {
            foreach (var p in pieces) if (p.Has(part, tri)) return p;
            return null;
        }
    }

    /// <summary>One mesh of the model (a model can have several).</summary>
    [Serializable]
    public class FacePainterPart
    {
        public string path = "";                 // where it is under the model ("" = the model itself)
        public Mesh mesh;                        // the original mesh (never changed)
        public Material[] materials = new Material[0];
        public Matrix4x4 at = Matrix4x4.identity; // from the part to the model
        public bool skinned;
    }

    /// <summary>Where a piece sits on its picture: the middle (0..1 across the picture), its size (in picture heights),
    /// its turn (degrees) and whether it's mirrored.</summary>
    [Serializable]
    public class FacePainterFrame
    {
        public Vector2 centre = new Vector2(0.5f, 0.5f);
        public Vector2 size = new Vector2(0.6f, 0.6f);
        public float turn;
        public bool flip;

        public FacePainterFrame Copy() => new FacePainterFrame { centre = centre, size = size, turn = turn, flip = flip };
    }

    /// <summary>A part of a picture you kept, to use again on other faces.</summary>
    [Serializable]
    public class FacePainterSpot
    {
        public string name = "Spot";
        public Texture2D picture;
        public FacePainterFrame frame = new FacePainterFrame();
    }

    public enum FacePainterLayout { Flat, ModelUVs }

    /// <summary>Faces of the model painted with one part of one picture.</summary>
    [Serializable]
    public class FacePainterPiece
    {
        public string name = "Piece";
        public Texture2D picture;
        public FacePainterFrame frame = new FacePainterFrame();
        public FacePainterLayout layout = FacePainterLayout.Flat;
        public Color tint = Color.white;
        public bool locked;                     // shuffling leaves it as it is
        public bool random;                     // made by "Paint every face randomly"
        public List<Vector2Int> faces = new List<Vector2Int>(); // x = part, y = triangle number
        public List<FacePainterPin> pins = new List<FacePainterPin>(); // points moved by hand on the picture

        [NonSerialized] HashSet<long> m_Set; [NonSerialized] int m_SetCount = -1;
        static long Key(int part, int tri) => ((long)part << 32) | (uint)tri;

        public bool Has(int part, int tri)
        {
            if (m_Set == null || m_SetCount != faces.Count) { m_Set = new HashSet<long>(); foreach (var f in faces) m_Set.Add(Key(f.x, f.y)); m_SetCount = faces.Count; }
            return m_Set.Contains(Key(part, tri));
        }
        public void Add(int part, int tri) { if (!Has(part, tri)) { faces.Add(new Vector2Int(part, tri)); m_Set.Add(Key(part, tri)); m_SetCount = faces.Count; } }
        public void Remove(int part, int tri) { if (Has(part, tri)) { faces.Remove(new Vector2Int(part, tri)); m_Set.Remove(Key(part, tri)); m_SetCount = faces.Count; } }
        public void Touched() { m_SetCount = -1; }

        public int Version()
        {
            unchecked { int h = 17 + (int)layout * 7919; foreach (var f in faces) h = h * 31 + f.x * 100003 + f.y; return h; }
        }

        public FacePainterPiece Copy()
        {
            return new FacePainterPiece { name = name, picture = picture, frame = frame.Copy(), layout = layout, tint = tint, locked = locked, random = random, faces = new List<Vector2Int>(faces), pins = pins.ConvertAll(p => new FacePainterPin { point = p.point, at = p.at }) };
        }
    }

    /// <summary>One point of a piece placed by hand: where it sits in the piece's frame (-0.5..0.5 across it), so it
    /// moves, turns and grows with the frame.</summary>
    [Serializable]
    public class FacePainterPin
    {
        public Vector2Int point;   // x = part, y = point (welded vertex)
        public Vector2 at;
    }

    public enum FacePainterUVs { Auto, KeepTheModels, MakeNew }
    public enum FacePainterRest { Original, OneColour }
    public enum FacePainterOutside { Repeat, Mirror, Stretch }

    [Serializable]
    public class FacePainterBakeSettings
    {
        public int size = 0;                   // 0 = the same size as the model's own texture
        public FacePainterUVs uvs = FacePainterUVs.Auto;
        public FacePainterRest rest = FacePainterRest.Original;
        public Color restColour = new Color(0.55f, 0.55f, 0.55f, 1f);
        public FacePainterOutside outside = FacePainterOutside.Repeat;
        public int padding = 4;
        public bool pixelLook;
        public bool putOnObject;               // off: nothing on the model changes until you ask
        public float restAngle = 40f;          // how much the rest of the model may bend inside one piece of the new UVs
    }

    public enum FacePainterTurn { None, Quarters, Any }

    [Serializable]
    public class FacePainterRandom
    {
        public int seed = 1;
        public bool pictures = true;           // each piece gets a random picture
        public bool spots = true;              // each piece gets a random place on its picture
        public bool useKeptSpots = true;       // ...one of the kept spots when its picture has some
        public FacePainterTurn turn = FacePainterTurn.Quarters;
        public float sizeMin = 0.25f, sizeMax = 0.7f;
        public float tint;                     // 0 = none, 1 = very different colours
        public float angle = 10f;              // "Paint every face randomly": how flat a face is
        public int variations = 4;
    }
}
