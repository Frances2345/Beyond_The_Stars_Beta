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

    public GameObject astroSpecialistPrefab;
    public float astroSpecialistCooldown = 7f;

    public GameObject astroStriderPrefab;
    public float astroStriderCooldown = 10f;

    [Header("AstroDemolisher (nivel de amenaza medio)")]
    public GameObject astroDemolisherPrefab;
    [Tooltip("Nivel de amenaza (puntaje) minimo para que aparezca. Medio = 60.")]
    public int astroDemolisherSpawnScore = 60;
    public bool spawnAstroDemolisherOnce = true;

    private float astroTrooperTimer;
    private float astroSpecialistTimer;
    private float astroStriderTimer;
    private Transform player;
    private Camera cachedCamera;
    private bool astroDemolisherSpawned;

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
        SpawnEnemy(astroDemolisherPrefab);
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

        SpawnByTimer(ref astroTrooperTimer, astroTrooperCooldown, astroTrooperPrefab);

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
            SpawnByTimer(ref astroStriderTimer, astroStriderCooldown, astroStriderPrefab);
        }
        else
        {
            astroStriderTimer = 0f;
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

    private void SpawnEnemy(GameObject enemyPrefab)
    {
        Camera cam = cachedCamera != null ? cachedCamera : (cachedCamera = Camera.main);
        if (cam == null) return;

        float halfHeight = cam.orthographicSize;
        float halfWidth = cam.aspect * halfHeight;
        Vector3 camCenter = cam.transform.position;

        float xMin = camCenter.x - halfWidth - distanciaExtra;
        float xMax = camCenter.x + halfWidth + distanciaExtra;
        float yMin = camCenter.y - halfHeight - distanciaExtra;
        float yMax = camCenter.y + halfHeight + distanciaExtra;

        Vector3 spawnPos;
        switch (Random.Range(0, 4))
        {
            case 0:
                spawnPos = new Vector3(xMin, Random.Range(yMin, yMax), 0f);
                break;
            case 1:
                spawnPos = new Vector3(xMax, Random.Range(yMin, yMax), 0f);
                break;
            case 2:
                spawnPos = new Vector3(Random.Range(xMin, xMax), yMin, 0f);
                break;
            default:
                spawnPos = new Vector3(Random.Range(xMin, xMax), yMax, 0f);
                break;
        }

        GameObject clone = Instantiate(enemyPrefab, spawnPos, Quaternion.identity);
        clone.SetActive(true);
        Debug.Log("Ha llegado un " + enemyPrefab.name + " .");
    }
}
