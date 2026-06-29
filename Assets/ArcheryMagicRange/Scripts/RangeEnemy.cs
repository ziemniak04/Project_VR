using UnityEngine;

public class RangeEnemy : MonoBehaviour
{
    private MagicRangeGame game;
    private Transform target;
    private Renderer enemyRenderer;
    private Renderer[] enemyRenderers;
    private Color baseColor;
    private bool dying;
    private float speed;
    private float wobbleOffset;
    private float bobOffsetY;
    private float flashTimer;
    private int health;

    public int ScoreValue { get; private set; }
    public Color BurstColor { get; private set; }

    public void Initialize(MagicRangeGame owner, Transform targetTransform, float moveSpeed, int maxHealth, int scoreValue, Color color)
    {
        game = owner;
        target = targetTransform;
        speed = moveSpeed;
        health = Mathf.Max(1, maxHealth);
        ScoreValue = scoreValue;
        BurstColor = color;
        baseColor = color;
        wobbleOffset = Random.Range(0f, 99f);
        bobOffsetY = 0f;

        enemyRenderer = GetComponent<Renderer>();
        enemyRenderers = GetComponentsInChildren<Renderer>(true);
        SetColor(baseColor);
    }

    private void Update()
    {
        if (dying || target == null)
        {
            return;
        }

        Vector3 basePosition = transform.position - Vector3.up * bobOffsetY;
        Vector3 targetPosition = target.position;
        Vector3 toTarget = targetPosition - basePosition;
        float distance = toTarget.magnitude;
        if (distance < 0.75f)
        {
            dying = true;
            game.EnemyReachedCore(this);
            return;
        }

        Vector3 move = toTarget.normalized * speed * Time.deltaTime;
        basePosition += move;
        bobOffsetY = Mathf.Sin(Time.time * 5f + wobbleOffset) * 0.006f;
        transform.position = basePosition + Vector3.up * bobOffsetY;
        transform.Rotate(Vector3.up, (60f + speed * 20f) * Time.deltaTime, Space.World);
        transform.Rotate(Vector3.right, 35f * Time.deltaTime, Space.Self);

        if (flashTimer > 0f)
        {
            flashTimer -= Time.deltaTime;
            SetColor(Color.white);
        }
        else
        {
            SetColor(baseColor);
        }
    }

    public void TakeDamage(int amount, Vector3 hitPosition)
    {
        if (dying)
        {
            return;
        }

        health -= Mathf.Max(1, amount);
        flashTimer = 0.08f;

        if (health <= 0)
        {
            dying = true;
            game.EnemyKilled(this, hitPosition);
            Destroy(gameObject);
        }
    }

    private void SetColor(Color color)
    {
        if (enemyRenderers == null || enemyRenderers.Length == 0)
        {
            if (enemyRenderer != null)
            {
                SetRendererColor(enemyRenderer, color);
            }
            return;
        }

        for (int i = 0; i < enemyRenderers.Length; i++)
        {
            if (enemyRenderers[i] != null)
            {
                SetRendererColor(enemyRenderers[i], color);
            }
        }
    }

    private static void SetRendererColor(Renderer renderer, Color color)
    {
        renderer.material.color = color;
        if (renderer.material.HasProperty("_BaseColor"))
        {
            renderer.material.SetColor("_BaseColor", color);
        }
        if (renderer.material.HasProperty("_EmissionColor"))
        {
            renderer.material.SetColor("_EmissionColor", color * 1.2f);
        }
    }
}
