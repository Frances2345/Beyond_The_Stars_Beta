using UnityEngine;

[DefaultExecutionOrder(-1000)]
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [Header("Jugador")]
    public GameObject playerPrefab;
    public Transform playerSpawnPoint;
    public Vector3 playerSpawnPosition = Vector3.zero;
    public bool spawnPlayerOnStart = true;

    [Header("Enemigos")]
    [Tooltip("Distancia extra fuera de la camara donde aparecen los enemigos.")]
    public float distanciaExtra = 2f;

    [Header("Progresion de spawns")]
    public bool useScoreSpawnProgression = false;
    public int astroSpecialistUnlockScore = 10;
    public int astroStriderUnlockScore = 10;

    public GameObject astroTrooperPrefab;
    public float astroTrooperCooldown = 5f;
    [Header("Frecuencia por amenaza")]
    public int reduceBasicSpawnsAboveScore = 100;
    [Min(1f)] public float astroTrooperCooldownMultiplierAtHighThreat = 1.6f;

    public GameObject astroSpecialistPrefab;
    public float astroSpecialistCooldown = 7f;

    public GameObject astroStriderPrefab;
    public float astroStriderCooldown = 10f;
    [Min(1f)] public float astroStriderCooldownMultiplierAtHighThreat = 1.6f;

    [Header("Astro Interceptor (amenaza alta)")]
    public GameObject astroInterceptorPrefab;
    public int astroInterceptorUnlockScore = 150;
    public float astroInterceptorCooldown = 14f;

    [Header("Astro Destructor (amenaza muy alta)")]
    public GameObject astroDestructorPrefab;
    public int astroDestructorUnlockScore = 250;
    public float astroDestructorCooldown = 28f;
    public bool spawnDestructorImmediatelyAtUnlock = true;

    [Header("AstroDemolisher (nivel de amenaza medio alto)")]
    public GameObject astroDemolisherPrefab;
    [Tooltip("Nivel de amenaza (puntaje) minimo para que aparezca. Medio alto = 45.")]
    public int astroDemolisherSpawnScore = 45;
    public bool spawnAstroDemolisherOnce = true;

    private float astroTrooperTimer;
    private float astroSpecialistTimer;
    private float astroStriderTimer;
    private float astroInterceptorTimer;
    private float astroDestructorTimer;
    private bool astroDestructorSpawnedOnce;
    private Transform player;
    private Camera cachedCamera;
    private bool astroDemolisherSpawned;
    private GameObject activeDemolisher;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        if (spawnPlayerOnStart)
        {
            SpawnPlayer();
        }

        PrepareSpawnTemplates();
    }

    private void PrepareSpawnTemplates()
    {
        DisableTemplate(astroTrooperPrefab);
        DisableTemplate(astroSpecialistPrefab);
        DisableTemplate(astroStriderPrefab);
        DisableTemplate(astroDemolisherPrefab);
        DisableTemplate(astroInterceptorPrefab);
        DisableTemplate(astroDestructorPrefab);
    }

    private void DisableTemplate(GameObject template)
    {
        if (template != null && template.scene.IsValid())
        {
            template.SetActive(false);
        }
    }

    void Start()
    {
        if (player == null && Player1.Instance != null)
        {
            player = Player1.Instance.transform;
        }

        cachedCamera = Camera.main;

        if (ScoreManager.Instance != null)
        {
            ScoreManager.Instance.OnScoreChanged += HandleThreatChanged;
            HandleThreatChanged(ScoreManager.Instance.CurrentScore);
        }
    }

    private void OnDestroy()
    {
        if (ScoreManager.Instance != null)
        {
            ScoreManager.Instance.OnScoreChanged -= HandleThreatChanged;
        }
    }

    private void HandleThreatChanged(int score)
    {
        if (astroDemolisherPrefab == null) return;
        if (spawnAstroDemolisherOnce && astroDemolisherSpawned) return;
        if (score < astroDemolisherSpawnScore) return;

        astroDemolisherSpawned = true;
        activeDemolisher = SpawnEnemy(astroDemolisherPrefab);
        Debug.Log("El nivel de amenaza es medio. ¡Ha aparecido el AstroDemolisher!");
    }

    private void SpawnPlayer()
    {
        Player1 existing = FindFirstObjectByType<Player1>();
        if (existing != null)
        {
            player = existing.transform;
            return;
        }

        if (playerPrefab == null)
        {
            Debug.LogWarning("GameManager: no hay playerPrefab asignado.");
            return;
        }

        Vector3 spawnPos = playerSpawnPoint != null ? playerSpawnPoint.position : playerSpawnPosition;
        GameObject clone = Instantiate(playerPrefab, spawnPos, Quaternion.identity);
        clone.name = "Player";
        player = clone.transform;
    }

    void Update()
    {
        if (Time.timeScale <= 0f) return;

        if (player == null)
        {
            if (Player1.Instance != null)
            {
                player = Player1.Instance.transform;
            }

            if (player == null) return;
        }

        int currentScore = ScoreManager.Instance != null ? ScoreManager.Instance.CurrentScore : 0;

        // Evita que entren enemigos mientras el AstroDemolisher siga vivo.
        if (activeDemolisher != null)
        {
            if (activeDemolisher.activeInHierarchy) return;
            activeDemolisher = null;
        }

        float trooperCooldown = astroTrooperCooldown * GetHighThreatCooldownMultiplier(currentScore, astroTrooperCooldownMultiplierAtHighThreat);
        float striderCooldown = astroStriderCooldown * GetHighThreatCooldownMultiplier(currentScore, astroStriderCooldownMultiplierAtHighThreat);
        SpawnByTimer(ref astroTrooperTimer, trooperCooldown, astroTrooperPrefab);

        if (!useScoreSpawnProgression || currentScore >= astroSpecialistUnlockScore)
        {
            SpawnByTimer(ref astroSpecialistTimer, astroSpecialistCooldown, astroSpecialistPrefab);
        }
        else
        {
            astroSpecialistTimer = 0f;
        }

        if (!useScoreSpawnProgression || currentScore >= astroStriderUnlockScore)
        {
            SpawnByTimer(ref astroStriderTimer, striderCooldown, astroStriderPrefab);
        }
        else
        {
            astroStriderTimer = 0f;
        }

        if (!useScoreSpawnProgression || currentScore >= astroInterceptorUnlockScore)
        {
            SpawnInterceptorByTimer();
        }
        else
        {
            astroInterceptorTimer = 0f;
        }

        if (!useScoreSpawnProgression || currentScore >= astroDestructorUnlockScore)
        {
            if (spawnDestructorImmediatelyAtUnlock && !astroDestructorSpawnedOnce && astroDestructorPrefab != null)
            {
                astroDestructorSpawnedOnce = SpawnEnemy(astroDestructorPrefab) != null;
                astroDestructorTimer = 0f;
            }
            else
            {
                SpawnDestructorByTimer();
            }
        }
        else
        {
            astroDestructorTimer = 0f;
        }
    }

    private void SpawnByTimer(ref float timer, float cooldown, GameObject enemyPrefab)
    {
        if (enemyPrefab == null || cooldown <= 0f)
        {
            timer = 0f;
            return;
        }

        timer += Time.deltaTime;
        if (timer < cooldown) return;

        timer = 0f;
        SpawnEnemy(enemyPrefab);
    }

    private float GetHighThreatCooldownMultiplier(int score, float baseMultiplier)
    {
        if (score < reduceBasicSpawnsAboveScore) return 1f;

        float tierMultiplier = 1f;
        if (score >= 1000) tierMultiplier = 3.2f;
        else if (score >= 700) tierMultiplier = 2.5f;
        else if (score >= 450) tierMultiplier = 2f;
        else if (score >= 250) tierMultiplier = 1.6f;
        else if (score >= 150) tierMultiplier = 1.25f;

        return Mathf.Max(1f, baseMultiplier) * tierMultiplier;
    }

    private void SpawnInterceptorByTimer()
    {
        if (astroInterceptorPrefab == null || astroInterceptorCooldown <= 0f)
        {
            astroInterceptorTimer = 0f;
            return;
        }

        astroInterceptorTimer += Time.deltaTime;
        if (astroInterceptorTimer < astroInterceptorCooldown) return;
        astroInterceptorTimer = 0f;
        SpawnEnemy(astroInterceptorPrefab, true);
    }

    private void SpawnDestructorByTimer()
    {
        if (astroDestructorPrefab == null || astroDestructorCooldown <= 0f)
        {
            astroDestructorTimer = 0f;
            return;
        }

        astroDestructorTimer += Time.deltaTime;
        if (astroDestructorTimer < astroDestructorCooldown) return;
        astroDestructorTimer = 0f;
        SpawnEnemy(astroDestructorPrefab);
    }

    private GameObject SpawnEnemy(GameObject enemyPrefab, bool onlyOpenZones = false)
    {
        Camera cam = cachedCamera != null ? cachedCamera : (cachedCamera = Camera.main);
        if (cam == null || enemyPrefab == null) return null;

        float halfHeight = cam.orthographicSize;
        float halfWidth = cam.aspect * halfHeight;
        Vector3 camCenter = cam.transform.position;

        float xMin = camCenter.x - halfWidth - distanciaExtra;
        float xMax = camCenter.x + halfWidth + distanciaExtra;
        float yMin = camCenter.y - halfHeight - distanciaExtra;
        float yMax = camCenter.y + halfHeight + distanciaExtra;

        Vector3 spawnPos = Vector3.zero;
        bool foundOpenZone = false;
        InfinitoFieldManager fieldManager = onlyOpenZones ? FindFirstObjectByType<InfinitoFieldManager>() : null;
        for (int attempt = 0; attempt < (onlyOpenZones ? 80 : 1); attempt++)
        {
            switch (Random.Range(0, 4))
            {
                case 0: spawnPos = new Vector3(xMin, Random.Range(yMin, yMax), 0f); break;
                case 1: spawnPos = new Vector3(xMax, Random.Range(yMin, yMax), 0f); break;
                case 2: spawnPos = new Vector3(Random.Range(xMin, xMax), yMin, 0f); break;
                default: spawnPos = new Vector3(Random.Range(xMin, xMax), yMax, 0f); break;
            }

            if (!onlyOpenZones || fieldManager == null || fieldManager.IsOpenZone(spawnPos))
            {
                foundOpenZone = true;
                break;
            }
        }

        if (onlyOpenZones && !foundOpenZone && fieldManager != null)
        {
            float searchRadius = Mathf.Max(fieldManager.chunkSize, Mathf.Max(halfWidth, halfHeight) + distanciaExtra);
            for (int attempt = 0; attempt < 240; attempt++)
            {
                float angle = Random.Range(0f, Mathf.PI * 2f);
                float radius = searchRadius + Random.Range(0f, fieldManager.chunkSize * 12f);
                Vector2 candidate = (Vector2)camCenter + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                if (!fieldManager.IsOpenZone(candidate)) continue;
                spawnPos = candidate;
                foundOpenZone = true;
                break;
            }
        }

        GameObject clone = Instantiate(enemyPrefab, spawnPos, Quaternion.identity);
        clone.SetActive(true);
        Debug.Log("Ha llegado un " + enemyPrefab.name + " .");
        return clone;
    }
}
