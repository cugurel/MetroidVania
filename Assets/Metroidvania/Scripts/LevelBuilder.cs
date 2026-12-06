using UnityEngine;
using UnityEngine.Tilemaps;

// Zemini, metin haritasından oyun başlarken Tilemap'e çizer.
// Haritayı Inspector'daki "Rows" listesinden düzenleyebilirsin:  # = zemin
// (Diğer harfler — düşman, bank vb. — kurulum menüsünde objelere dönüşür.)
[RequireComponent(typeof(Tilemap))]
public class LevelBuilder : MonoBehaviour
{
    public TileBase groundTile;
    [Tooltip("Üstü boş olan zemin karolarında kullanılır (çimenli)")]
    public TileBase groundTopTile;
    public string[] rows;

    void Awake()
    {
        Build();
    }

    public void Build()
    {
        Tilemap tilemap = GetComponent<Tilemap>();
        tilemap.ClearAllTiles();
        if (rows == null || rows.Length == 0) return;

        int height = rows.Length;
        for (int row = 0; row < height; row++)
        {
            int y = height - 1 - row; // üstteki satır en yüksek y
            string line = rows[row];
            for (int x = 0; x < line.Length; x++)
            {
                if (line[x] != '#') continue;
                bool emptyAbove = row == 0 || x >= rows[row - 1].Length || rows[row - 1][x] != '#';
                TileBase tile = emptyAbove && groundTopTile != null ? groundTopTile : groundTile;
                tilemap.SetTile(new Vector3Int(x, y, 0), tile);
            }
        }

        // Çarpışma şeklini hemen güncelle (karakter ilk karede düşmesin)
        TilemapCollider2D col = GetComponent<TilemapCollider2D>();
        if (col != null) col.ProcessTilemapChanges();
    }

    // Editörde (oyun çalışmıyorken) seviyeyi Scene görünümünde kutularla göster
    void OnDrawGizmos()
    {
        if (Application.isPlaying || rows == null) return;

        Gizmos.color = new Color(0.55f, 0.38f, 0.25f, 0.6f);
        int height = rows.Length;
        Vector3 origin = transform.position;
        for (int row = 0; row < height; row++)
        {
            int y = height - 1 - row;
            string line = rows[row];
            for (int x = 0; x < line.Length; x++)
            {
                if (line[x] == '#')
                    Gizmos.DrawCube(origin + new Vector3(x + 0.5f, y + 0.5f, 0f), Vector3.one * 0.95f);
            }
        }
    }
}
