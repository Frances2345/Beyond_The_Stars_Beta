using System.Collections.Generic;
using UnityEngine;

public class InfinitoFieldManager : MonoBehaviour
{
    [Header("Referencias")]
    public GameObject asteroidTemplate;
    public Transform player;

    [Header("Zonas (mundo abierto)")]
    public float chunkSize = 80f;
    public int spawnRadiusChunks = 2;
    public int minAsteroidsPerChunk = 3;
    public int maxAsteroidsPerChunk = 6;
    public float chunkEdgePadding = 6f;
    public float spawnCheckInterval = 0.5f;
    public int maxActiveAsteroids = 220;

    [Header("Densidad de zonas")]
    public int worldSeed = 2481;
    [Range(0, 100)] public int openZonePercent = 25;
    [Range(0, 100)] public int sparseZonePercent = 45;
    public int sparseMinAsteroids = 1;
    public int sparseMaxAsteroids = 2;

    [Header("Activacion por vista de camara")]
    public float offscreenMargin = 8f;
    public float activationMargin = 12f;
    public float deactivationMargin = 64f;
    public float destroyDistance = 400f;
    public float manageInterval = 0.5f;

    [Header("Enemigos")]
    public bool cullEnemies = true;
    public int maxEnemies = 45;
    public float enemyDespawnMargin = 60f;

    private readonly HashSet<Vector2Int> generatedChunks = new HashSet<Vector2Int>();
    private readonly List<GameObject> spawnTemplates = new List<GameObject>();
    private readonly HashSet<GameObject> templateSet = new HashSet<GameObject>();
    private readonly List<GameObject> knownEnemies = new List<GameObject>();
    private readonly HashSet<GameObject> knownEnemySet = new HashSet<GameObject>();
    private float spawnTimer;
    private float manageTimer;
    private Camera cam;
    private float lastOrthoSize = -1f;
    private float lastAspect = -1f;

    private enum ZoneDensity { Open, Sparse, Dense }

    void Awake()
    {
        cam = Camera.main;
        CleanAsteroidIgnorers();
        AddAsteroidHitboxes();
        BuildTemplates();
    }

    void AddAsteroidHitboxes()
    {
        Asteroids[] existing = FindObjectsByType<Asteroids>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (Asteroids a in existing)
        {
            if (a == null) continue;
            if (a.GetComponent<AsteroidHitbox>() == null) a.gameObject.AddComponent<AsteroidHitbox>();
        }
    }

    void CleanAsteroidIgnorers()
    {
        Asteroids[] existing = FindObjectsByType<Asteroids>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (Asteroids a in existing)
        {
            if (a == null) continue;
            CollisionIgnorer ignorer = a.GetComponent<CollisionIgnorer>();
            if (ignorer != null) Destroy(ignorer);
        }
    }

    void Start()
    {
        if (player == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) player = p.transform;
        }
        CacheCurrentlyActiveEnemies();
        AstroAlerts.OnPlayerMarked += CallStoredEnemies;
    }

    private void OnDestroy()
    {
        AstroAlerts.OnPlayerMarked -= CallStoredEnemies;
    }

    void BuildTemplates()
    {
        if (asteroidTemplate == null) return;

        Asteroids[] existing = FindObjectsByType<Asteroids>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        HashSet<AsteroidsSO> seen = new HashSet<AsteroidsSO>();

        foreach (Asteroids a in existing)
        {
            if (a == null || a.data == null) continue;
            if (!seen.Add(a.data)) continue;

            GameObject template = Instantiate(a.gameObject);
            template.name = "AsteroidSpawnTemplate_" + a.data.name;
            CollisionIgnorer ignorer = template.GetComponent<CollisionIgnorer>();
            if (ignorer != null) Destroy(ignorer);
            template.SetActive(false);
            spawnTemplates.Add(template);
            templateSet.Add(template);
        }

        if (spawnTemplates.Count == 0)
        {
            GameObject fallback = Instantiate(asteroidTemplate);
            fallback.name = "AsteroidSpawnTemplate";
            CollisionIgnorer fallbackIgnorer = fallback.GetComponent<CollisionIgnorer>();
            if (fallbackIgnorer != null) Destroy(fallbackIgnorer);
            fallback.SetActive(false);
            spawnTemplates.Add(fallback);
            templateSet.Add(fallback);
        }
    }

    void Update()
    {
        if (player == null) return;
        if (cam == null)
        {
            cam = Camera.main;
            if (cam == null) return;
        }

        bool zoomChanged = Mathf.Abs(cam.orthographicSize - lastOrthoSize) > 0.01f ||
                           Mathf.Abs(cam.aspect - lastAspect) > 0.001f;

        if (zoomChanged)
        {
            lastOrthoSize = cam.orthographicSize;
            lastAspect = cam.aspect;

            spawnTimer = spawnCheckInterval;
            ManageAsteroids();
        }

        spawnTimer += Time.deltaTime;
        if (spawnTimer >= spawnCheckInterval)
        {
            spawnTimer = 0f;
            GenerateChunks();
        }

        manageTimer += Time.deltaTime;
        if (manageTimer >= manageInterval)
        {
            manageTimer = 0f;
            ManageAsteroids();
            if (cullEnemies) CullEnemies();
        }
    }

    Vector2Int WorldToChunk(Vector2 position)
    {
        return new Vector2Int(
            Mathf.FloorToInt(position.x / chunkSize),
            Mathf.FloorToInt(position.y / chunkSize));
    }

    Rect GetChunkRect(Vector2Int cell)
    {
        float centerX = (cell.x + 0.5f) * chunkSize;
        float centerY = (cell.y + 0.5f) * chunkSize;
        return new Rect(
            centerX - chunkSize * 0.5f,
            centerY - chunkSize * 0.5f,
            chunkSize,
            chunkSize);
    }

    Rect GetViewRect(float margin)
    {
        if (cam == null) return new Rect(0f, 0f, 0f, 0f);

        float halfHeight = cam.orthographicSize + margin;
        float halfWidth = cam.aspect * cam.orthographicSize + margin;
        Vector3 c = cam.transform.position;
        return new Rect(c.x - halfWidth, c.y - halfHeight, halfWidth * 2f, halfHeight * 2f);
    }

    Rect GetCameraRect()
    {
        return GetViewRect(offscreenMargin);
    }

    void GenerateChunks()
    {
        if (spawnTemplates.Count == 0 || cam == null) return;

        int active = CountActiveAsteroids();
        if (active >= maxActiveAsteroids) return;

        Rect cameraRect = GetCameraRect();
        Vector2 center = cameraRect.center;
        Vector2Int pc = WorldToChunk(center);

        int extraX = Mathf.CeilToInt((cameraRect.width * 0.5f) / chunkSize) + spawnRadiusChunks;
        int extraY = Mathf.CeilToInt((cameraRect.height * 0.5f) / chunkSize) + spawnRadiusChunks;

        for (int x = -extraX; x <= extraX; x++)
        {
            for (int y = -extraY; y <= extraY; y++)
            {
                Vector2Int cell = new Vector2Int(pc.x + x, pc.y + y);
                if (generatedChunks.Contains(cell)) continue;

                Rect chunkRect = GetChunkRect(cell);
                if (chunkRect.Overlaps(cameraRect)) continue;

                active += GenerateChunk(cell, chunkRect);
                if (active >= maxActiveAsteroids) return;
            }
        }
    }

    int GenerateChunk(Vector2Int cell, Rect chunkRect)
    {
        ZoneDensity density = GetZoneDensity(cell);
        int count = density == ZoneDensity.Open ? 0 : density == ZoneDensity.Sparse
            ? Random.Range(sparseMinAsteroids, sparseMaxAsteroids + 1)
            : Random.Range(minAsteroidsPerChunk, maxAsteroidsPerChunk + 1);

        float minX = chunkRect.xMin + chunkEdgePadding;
        float maxX = chunkRect.xMax - chunkEdgePadding;
        float minY = chunkRect.yMin + chunkEdgePadding;
        float maxY = chunkRect.yMax - chunkEdgePadding;

        for (int i = 0; i < count; i++)
        {
            float x = Random.Range(minX, maxX);
            float y = Random.Range(minY, maxY);
            GameObject template = spawnTemplates[Random.Range(0, spawnTemplates.Count)];
            GameObject asteroid = Instantiate(template, new Vector3(x, y, 0f), Quaternion.identity);
            asteroid.SetActive(true);
            if (asteroid.GetComponent<AsteroidHitbox>() == null) asteroid.AddComponent<AsteroidHitbox>();
        }

        generatedChunks.Add(cell);
        return count;
    }

    public bool IsOpenZone(Vector2 worldPosition)
    {
        return GetZoneDensity(WorldToChunk(worldPosition)) == ZoneDensity.Open;
    }

    private ZoneDensity GetZoneDensity(Vector2Int cell)
    {
        unchecked
        {
            int hash = cell.x * 73856093 ^ cell.y * 19349663 ^ worldSeed * 83492791;
            int roll = Mathf.Abs(hash % 100);
            int openThreshold = Mathf.Clamp(openZonePercent, 0, 100);
            int sparseThreshold = Mathf.Clamp(openThreshold + sparseZonePercent, openThreshold, 100);
            if (roll < openThreshold) return ZoneDensity.Open;
            if (roll < sparseThreshold) return ZoneDensity.Sparse;
            return ZoneDensity.Dense;
        }
    }

    int CountActiveAsteroids()
    {
        return FindObjectsByType<Asteroids>(FindObjectsSortMode.None).Length;
    }

    void ManageAsteroids()
    {
        Asteroids[] asteroids = FindObjectsByType<Asteroids>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (asteroids.Length == 0) return;

        Vector2 playerPos = player.position;
        Rect visible = GetViewRect(activationMargin);
        Rect trailing = GetViewRect(deactivationMargin);

        foreach (Asteroids a in asteroids)
        {
            if (a == null) continue;
            if (templateSet.Contains(a.gameObject)) continue;

            Vector2 pos = a.transform.position;
            float distance = Vector2.Distance(pos, playerPos);
            bool isActive = a.gameObject.activeSelf;

            if (destroyDistance > 0f && distance > destroyDistance && !trailing.Contains(pos))
            {
                Destroy(a.gameObject);
            }
            else if (isActive && !trailing.Contains(pos))
            {
                a.gameObject.SetActive(false);
            }
            else if (!isActive && visible.Contains(pos))
            {
                a.gameObject.SetActive(true);
            }
        }
    }

    void CullEnemies()
    {
        Rect keep = GetViewRect(enemyDespawnMargin);
        CacheCurrentlyActiveEnemies();
        Vector2 playerPosition = player != null ? (Vector2)player.position : Vector2.zero;
        for (int i = knownEnemies.Count - 1; i >= 0; i--)
        {
            GameObject enemy = knownEnemies[i];
            if (enemy == null)
            {
                knownEnemySet.Remove(enemy);
                knownEnemies.RemoveAt(i);
                continue;
            }

            // Estos enemigos permanecen activos aunque salgan de la zona de culling.
            if (enemy.GetComponent<AstroDemolisher>() != null || enemy.GetComponent<AstroDestructor>() != null) continue;

            Vector2 pos = enemy.transform.position;
            if (enemy.activeSelf && !keep.Contains(pos)) enemy.SetActive(false);
            else if (!enemy.activeSelf && keep.Contains(pos)) enemy.SetActive(true);
        }
    }

    private void CacheCurrentlyActiveEnemies()
    {
        GameObject[] activeEnemies = GameObject.FindGameObjectsWithTag("Enemy");
        foreach (GameObject enemy in activeEnemies)
        {
            if (enemy != null && knownEnemySet.Add(enemy)) knownEnemies.Add(enemy);
        }
    }

    private void CallStoredEnemies()
    {
        CacheCurrentlyActiveEnemies();
        foreach (GameObject enemy in knownEnemies)
        {
            if (enemy == null || enemy.activeSelf || enemy.GetComponent<AstroDemolisher>() != null || enemy.GetComponent<AstroDestructor>() != null) continue;
            enemy.SetActive(true);
        }
    }
}
