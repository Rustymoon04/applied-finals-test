using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class EnhancedMeshGenerator : MonoBehaviour
{
    [Header("Rendering")]
    public Material material;

    [Header("Player Settings")]
    public float moveSpeed = 6f;
    public float airControlMultiplier = 0.5f;
    public float jumpForce = 12f;

    [Header("Prefabs & UI")]
    public Text hpText;
    public TextMeshProUGUI timerText;

    [Header("Camera")]
    public PlayerCameraFollow cameraFollow;

    private Mesh cubeMesh;

    // Player with Rigidbody
    private GameObject playerObject;
    private Rigidbody playerRigidbody;
    private BoxCollider playerCollider;
    private bool isGrounded = false;
    private bool isInvincible = false;

    private float constantZ = 0f;
    private float playerWidth = 1f;
    private float playerHeight = 1f;
    private float playerDepth = 1f;

    private int playerLives = 3;
    private float timer = 0f;
    private bool gameOver = false;

    private class Fireball
    {
        public GameObject obj;
        public Rigidbody rb;
        public float lifetime = 3f;
    }

    private class Powerup
    {
        public GameObject obj;
        public bool active = true;
        public int type = 0;
    }

    private class Enemy
    {
        public GameObject obj;
        public Vector3 startPos;
        public float speed = 2f;
        public float distance = 3f;
        public int direction = 1;
        public bool active = true;
    }

    private List<Powerup> powerups = new List<Powerup>();
    private List<Fireball> fireballs = new List<Fireball>();
    private List<Enemy> enemies = new List<Enemy>();

    void Start()
    {
        // Setup camera if not assigned
        SetupCamera();

        CreateCubeMesh();
        CreatePlayerWithPhysics();

        // Make sure camera starts in a good place once the player exists
        if (cameraFollow != null && playerObject != null)
        {
            cameraFollow.transform.position = playerObject.transform.position + cameraFollow.offset;
            cameraFollow.transform.LookAt(playerObject.transform.position);
        }

        GenerateWorld();
        GeneratePowerups();
        GenerateEnemies();
        UpdateUI();
    }

    void SetupCamera()
    {
        if (cameraFollow == null)
        {
            Camera mainCamera = Camera.main;
            if (mainCamera != null)
            {
                cameraFollow = mainCamera.GetComponent<PlayerCameraFollow>();
                if (cameraFollow == null)
                {
                    cameraFollow = mainCamera.gameObject.AddComponent<PlayerCameraFollow>();
                }
            }
            else
            {
                GameObject cameraObj = new GameObject("PlayerCamera");
                Camera cam = cameraObj.AddComponent<Camera>();
                cameraFollow = cameraObj.AddComponent<PlayerCameraFollow>();
                cam.tag = "MainCamera";

                // Give newly created camera a reasonable starting transform
                cameraObj.transform.position = new Vector3(0, 5f, -15f);
                cameraObj.transform.rotation = Quaternion.Euler(20f, 0f, 0f);
            }

            // Configure camera follow settings
            cameraFollow.offset = new Vector3(0, 5, -15);
            cameraFollow.smoothSpeed = 0.125f;
        }
    }

    void Update()
    {
        if (gameOver)
        {
            if (Input.GetKeyDown(KeyCode.R))
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene(
                    UnityEngine.SceneManagement.SceneManager.GetActiveScene().name
                );
            }
            return;
        }

        timer += Time.deltaTime;
        UpdateTimerUI();

        HandleInput();
        CheckGrounded();
        UpdateEnemies();
        UpdateFireballs();
        UpdateCamera();
    }

    void FixedUpdate()
    {
        if (gameOver) return;

        if (playerRigidbody != null)
        {
            ApplyMovement();
        }
    }

    void UpdateCamera()
    {
        // Update camera to follow player - SIMPLE like professor's code
        if (cameraFollow != null && playerObject != null)
        {
            cameraFollow.SetPlayerPosition(playerObject.transform.position);
        }
    }

    void HandleInput()
    {
        if (Input.GetKeyDown(KeyCode.F))
        {
            ShootFireball();
        }
    }

    void CreatePlayerWithPhysics()
    {
        playerObject = new GameObject("Player");
        playerObject.transform.position = new Vector3(0, 5, constantZ);

        // Add Rigidbody
        playerRigidbody = playerObject.AddComponent<Rigidbody>();
        playerRigidbody.mass = 1f;
        playerRigidbody.linearDamping = 0f;          // was linearDamping
        playerRigidbody.angularDamping = 0.05f; // was angularDamping
        playerRigidbody.useGravity = true;
        playerRigidbody.interpolation = RigidbodyInterpolation.Interpolate;
        playerRigidbody.collisionDetectionMode = CollisionDetectionMode.Continuous;
        playerRigidbody.constraints = RigidbodyConstraints.FreezeRotation | RigidbodyConstraints.FreezePositionZ;

        // Add BoxCollider
        playerCollider = playerObject.AddComponent<BoxCollider>();
        playerCollider.size = new Vector3(playerWidth, playerHeight, playerDepth);
        playerCollider.center = Vector3.zero;

        // Add visual mesh
        MeshFilter mf = playerObject.AddComponent<MeshFilter>();
        mf.mesh = cubeMesh;
        MeshRenderer mr = playerObject.AddComponent<MeshRenderer>();
        mr.material = material;

        // Add collision handler
        PlayerCollisionHandler handler = playerObject.AddComponent<PlayerCollisionHandler>();
        handler.Initialize(this);
    }

    [System.Obsolete]
    void ApplyMovement()
    {
        float horizontal = 0;
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) horizontal -= 1;
        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) horizontal += 1;

        float effectiveSpeed = isGrounded ? moveSpeed : moveSpeed * airControlMultiplier;

        Vector3 velocity = playerRigidbody.linearVelocity;
        velocity.x = horizontal * effectiveSpeed;
        playerRigidbody.linearVelocity = velocity;
    }

    [System.Obsolete]
    void CheckGrounded()
    {
        if (playerCollider == null) return;

        Vector3 origin = playerObject.transform.position;
        float rayLength = (playerHeight * 0.5f) + 0.1f;

        RaycastHit hit;
        isGrounded = Physics.Raycast(origin, Vector3.down, out hit, rayLength);

        // Jump
        if (isGrounded && Input.GetKeyDown(KeyCode.Space))
        {
            playerRigidbody.linearVelocity = new Vector3(playerRigidbody.linearVelocity.x, jumpForce, 0);
        }
    }

    public void OnPlayerTriggerEnter(Collider other)
    {
        string objName = other.gameObject.name;

        if (objName.StartsWith("Powerup"))
        {
            CollectPowerup(other.gameObject);
        }
        else if (objName.StartsWith("Enemy") && !isInvincible)
        {
            HitPlayer();
        }
        else if (objName.StartsWith("Spike") && !isInvincible)
        {
            KillPlayer();
        }
    }

    void CollectPowerup(GameObject powerupObj)
    {
        foreach (var p in powerups)
        {
            if (p.obj == powerupObj && p.active)
            {
                p.active = false;

                switch (p.type)
                {
                    case 0: // Invincibility
                        isInvincible = true;
                        CancelInvoke(nameof(RemoveInvincibility));
                        Invoke(nameof(RemoveInvincibility), 3f);
                        break;
                    case 1: // Fireball
                        ShootFireball();
                        break;
                    case 2: // Extra life
                        playerLives++;
                        UpdateUI();
                        break;
                }

                Destroy(powerupObj);
                break;
            }
        }
    }

    void KillPlayer()
    {
        playerLives = 0;
        UpdateUI();
        gameOver = true;
    }

    void HitPlayer()
    {
        if (isInvincible) return;

        playerLives--;
        UpdateUI();

        if (playerLives <= 0)
        {
            KillPlayer();
        }
        else
        {
            isInvincible = true;
            CancelInvoke(nameof(RemoveInvincibility));
            Invoke(nameof(RemoveInvincibility), 1f);
        }
    }

    void RemoveInvincibility()
    {
        isInvincible = false;
    }

    void GenerateEnemies()
    {
        SpawnEnemy(new Vector3(12, 1, constantZ));
        SpawnEnemy(new Vector3(22, 1, constantZ));
        SpawnEnemy(new Vector3(35, 1, constantZ));
    }

    void SpawnEnemy(Vector3 start)
    {
        GameObject enemyObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        enemyObj.transform.position = start;
        enemyObj.transform.localScale = Vector3.one;
        enemyObj.name = "Enemy";

        BoxCollider col = enemyObj.GetComponent<BoxCollider>();
        col.isTrigger = true;

        MeshRenderer mr = enemyObj.GetComponent<MeshRenderer>();
        if (material) mr.material = material;

        Enemy enemy = new Enemy
        {
            obj = enemyObj,
            startPos = start,
            active = true
        };
        enemies.Add(enemy);
    }

    void UpdateEnemies()
    {
        foreach (var e in enemies)
        {
            if (!e.active || e.obj == null) continue;

            Vector3 pos = e.obj.transform.position;
            pos.x += e.direction * e.speed * Time.deltaTime;

            if (Mathf.Abs(pos.x - e.startPos.x) > e.distance)
                e.direction *= -1;

            e.obj.transform.position = pos;
        }
    }

    void GeneratePowerups()
    {
        SpawnPowerup(new Vector3(8, 2, constantZ), 0);
        SpawnPowerup(new Vector3(18, 3, constantZ), 1);
        SpawnPowerup(new Vector3(30, 4, constantZ), 2);
    }

    void SpawnPowerup(Vector3 pos, int type)
    {
        GameObject powerupObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        powerupObj.transform.position = pos;
        powerupObj.transform.localScale = Vector3.one * 0.6f;
        powerupObj.name = "Powerup_" + type;

        BoxCollider col = powerupObj.GetComponent<BoxCollider>();
        col.isTrigger = true;

        MeshRenderer mr = powerupObj.GetComponent<MeshRenderer>();
        if (material) mr.material = material;

        Powerup powerup = new Powerup
        {
            obj = powerupObj,
            active = true,
            type = type
        };
        powerups.Add(powerup);
    }

    void ShootFireball()
    {
        if (playerObject == null) return;

        Vector3 start = playerObject.transform.position + Vector3.right * 1.5f;
        GameObject fireballObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        fireballObj.transform.position = start;
        fireballObj.transform.localScale = Vector3.one * 0.5f;
        fireballObj.name = "Fireball";

        Rigidbody rb = fireballObj.AddComponent<Rigidbody>();
        rb.useGravity = false;
        rb.linearVelocity = Vector3.right * 12f;  // was linearVelocity

        SphereCollider col = fireballObj.GetComponent<SphereCollider>();
        col.isTrigger = true;

        MeshRenderer mr = fireballObj.GetComponent<MeshRenderer>();
        if (material) mr.material = material;

        Fireball fireball = new Fireball
        {
            obj = fireballObj,
            rb = rb,
            lifetime = 3f
        };
        fireballs.Add(fireball);
    }

    void UpdateFireballs()
    {
        for (int i = fireballs.Count - 1; i >= 0; i--)
        {
            Fireball f = fireballs[i];
            if (f.obj == null)
            {
                fireballs.RemoveAt(i);
                continue;
            }

            f.lifetime -= Time.deltaTime;

            if (f.lifetime <= 0 || Mathf.Abs(f.obj.transform.position.x) > 50f)
            {
                Destroy(f.obj);
                fireballs.RemoveAt(i);
                continue;
            }

            // Check collision with enemies
            Collider[] hits = Physics.OverlapSphere(f.obj.transform.position, 0.5f);
            foreach (var hit in hits)
            {
                if (hit.gameObject.name.StartsWith("Enemy"))
                {
                    foreach (var e in enemies)
                    {
                        if (e.obj == hit.gameObject && e.active)
                        {
                            e.active = false;
                            Destroy(e.obj);
                            Destroy(f.obj);
                            fireballs.RemoveAt(i);
                            goto NextFireball;
                        }
                    }
                }
            }

        NextFireball:;
        }
    }

    void GenerateWorld()
    {
        // Main ground platform
        for (int i = -5; i < 50; i++)
        {
            Vector3 pos = new Vector3(i * 3f, -1, constantZ);
            CreateStaticPlatform(pos, new Vector3(3f, 1f, 1f), false);
        }

        // Floating platforms
        CreateStaticPlatform(new Vector3(12f, 3f, constantZ), new Vector3(4f, 1f, 1f), false);
        CreateStaticPlatform(new Vector3(22f, 5f, constantZ), new Vector3(5f, 1f, 1f), false);
        CreateStaticPlatform(new Vector3(35f, 4f, constantZ), new Vector3(4f, 1f, 1f), false);
        CreateStaticPlatform(new Vector3(48f, 6f, constantZ), new Vector3(6f, 1f, 1f), false);

        // Obstacles - instakill spikes
        CreateStaticPlatform(new Vector3(25f, 0.5f, constantZ), new Vector3(1f, 3f, 1f), true);
        CreateStaticPlatform(new Vector3(40f, 0.5f, constantZ), new Vector3(1f, 2f, 1f), true);
        CreateStaticPlatform(new Vector3(55f, 0.5f, constantZ), new Vector3(1f, 4f, 1f), true);

        // Goal
        CreateStaticPlatform(new Vector3(70f, 3f, constantZ), new Vector3(3f, 4f, 1f), false);
    }

    void CreateStaticPlatform(Vector3 pos, Vector3 scale, bool isInstakill)
    {
        GameObject platform = GameObject.CreatePrimitive(PrimitiveType.Cube);
        platform.transform.position = pos;
        platform.transform.localScale = scale;
        platform.isStatic = true;
        platform.name = isInstakill ? "Spike" : "Platform";

        if (isInstakill)
        {
            BoxCollider col = platform.GetComponent<BoxCollider>();
            col.isTrigger = true;
        }

        MeshRenderer mr = platform.GetComponent<MeshRenderer>();
        if (material) mr.material = material;
    }

    void CreateCubeMesh()
    {
        GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cubeMesh = temp.GetComponent<MeshFilter>().sharedMesh;
        Destroy(temp); // safer at runtime than DestroyImmediate
    }

    void UpdateUI()
    {
        if (hpText) hpText.text = "HP: " + playerLives;
        if (gameOver && hpText) hpText.text = "GAME OVER! Press R";
    }

    void UpdateTimerUI()
    {
        if (timerText) timerText.text = "Time: " + timer.ToString("F2") + "s";
    }
}

public class PlayerCollisionHandler : MonoBehaviour
{
    private EnhancedMeshGenerator manager;

    public void Initialize(EnhancedMeshGenerator mgr)
    {
        manager = mgr;
    }

    void OnTriggerEnter(Collider other)
    {
        if (manager != null)
        {
            manager.OnPlayerTriggerEnter(other);
        }
    }
}
