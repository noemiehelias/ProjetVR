using UnityEngine;

// Décrit la grille de la ville : des rues régulières qui se croisent et délimitent des îlots.
// Le noeud (0,0) (carrefour sud-ouest) est à la position de cet objet.
// Utilisé par les voitures (navigation) et par l'hélicoptère (limites de vol).
public class CityLayout : MonoBehaviour
{
    [Header("Grille")]
    [Tooltip("Nombre d'îlots selon X.")]
    [SerializeField] private int blocksX = 8;
    [Tooltip("Nombre d'îlots selon Z.")]
    [SerializeField] private int blocksZ = 8;
    [Tooltip("Largeur d'une rue (une tuile de route), en mètres.")]
    [SerializeField] private float cellSize = 14f;
    [Tooltip("Nombre de tuiles par côté d'un îlot.")]
    [SerializeField] private int blockCells = 4;

    public int BlocksX => blocksX;
    public int BlocksZ => blocksZ;
    public float CellSize => cellSize;
    public int BlockCells => blockCells;

    // Distance entre deux rues parallèles (îlot + une rue).
    public float Period => (blockCells + 1) * cellSize;

    // Taille totale de la ville, d'un bord de rue extérieur à l'autre.
    public Vector2 Size => new Vector2(blocksX * Period + cellSize, blocksZ * Period + cellSize);

    public Vector3 Center => transform.position + new Vector3(blocksX * Period, 0f, blocksZ * Period) * 0.5f;

    // Utilisé par le générateur de scène (éditeur).
    public void Configure(int newBlocksX, int newBlocksZ, float newCellSize, int newBlockCells)
    {
        blocksX = newBlocksX;
        blocksZ = newBlocksZ;
        cellSize = newCellSize;
        blockCells = newBlockCells;
    }

    // Position d'un carrefour (i entre 0 et blocksX, j entre 0 et blocksZ).
    public Vector3 NodePosition(int i, int j)
    {
        return transform.position + new Vector3(i * Period, 0f, j * Period);
    }

    public Vector3 NodePosition(Vector2Int node)
    {
        return NodePosition(node.x, node.y);
    }

    public bool IsValidNode(Vector2Int node)
    {
        return node.x >= 0 && node.x <= blocksX && node.y >= 0 && node.y <= blocksZ;
    }

    // Carrefour le plus proche d'une position du monde.
    public Vector2Int ClosestNode(Vector3 worldPosition)
    {
        Vector3 local = worldPosition - transform.position;
        int i = Mathf.Clamp(Mathf.RoundToInt(local.x / Period), 0, blocksX);
        int j = Mathf.Clamp(Mathf.RoundToInt(local.z / Period), 0, blocksZ);
        return new Vector2Int(i, j);
    }

    // Coin sud-ouest de l'intérieur d'un îlot (bx entre 0 et blocksX-1).
    public Vector3 BlockMin(int bx, int bz)
    {
        return NodePosition(bx, bz) + new Vector3(cellSize * 0.5f, 0f, cellSize * 0.5f);
    }

    public Vector3 BlockCenter(int bx, int bz)
    {
        return NodePosition(bx, bz) + new Vector3(Period * 0.5f, 0f, Period * 0.5f);
    }

    public float BlockInnerSize => blockCells * cellSize;

    // Zone (au sol) couverte par la ville.
    public Bounds GroundBounds
    {
        get
        {
            Vector2 size = Size;
            return new Bounds(Center, new Vector3(size.x, 0f, size.y));
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        for (int i = 0; i <= blocksX; i++)
        {
            Gizmos.DrawLine(NodePosition(i, 0), NodePosition(i, blocksZ));
        }
        for (int j = 0; j <= blocksZ; j++)
        {
            Gizmos.DrawLine(NodePosition(0, j), NodePosition(blocksX, j));
        }
    }
}
