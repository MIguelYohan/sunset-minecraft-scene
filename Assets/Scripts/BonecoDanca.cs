using System.Collections.Generic;
using UnityEngine;
using SunsetMinecraft;

/// <summary>
/// Faz o bonequinho dançar girando os ossos (Hips, Spine, Head, Arm_R/L, Leg_R/L).
/// Coloque no objeto raiz do modelo importado (o que contém o osso "Root").
/// </summary>
public class BonecoDanca : MonoBehaviour
{
    public enum Estilo { Balanço, Robô, Pulo, Maluco }

    [Header("Ritmo")]
    public Estilo estilo = Estilo.Balanço;
    [Range(60, 200)] public float bpm = 120f;
    [Range(0f, 2f)] public float intensidade = 1f;
    public bool dancando = true;
    [Tooltip("Suaviza a troca entre dançando/parado")]
    public float suavizacao = 6f;

    [Header("Dia / Noite")]
    [Tooltip("Se ligado, o boneco só dança quando for noite (usa o AstroDayNightCycle da cena).")]
    public bool dancarSoDeNoite = true;
    [Tooltip("Deixe vazio para procurar o AstroDayNightCycle na cena automaticamente.")]
    public AstroDayNightCycle ciclo;

    [Header("Inverter se algum lado ficar errado")]
    public bool inverterBracos = false;
    public bool inverterPernas = false;

    Transform hips, spine, head, armR, armL, legR, legL;
    Quaternion qHips, qSpine, qHead, qArmR, qArmL, qLegR, qLegL;
    Vector3 posHips;
    float peso;       // 0 = parado, 1 = dançando
    float fase;       // tempo em batidas

    void Awake()
    {
        var mapa = new Dictionary<string, Transform>();
        foreach (var t in GetComponentsInChildren<Transform>(true)) mapa[t.name] = t;

        hips  = Achar(mapa, "Hips");
        spine = Achar(mapa, "Spine");
        head  = Achar(mapa, "Head");
        armR  = Achar(mapa, "Arm_R");
        armL  = Achar(mapa, "Arm_L");
        legR  = Achar(mapa, "Leg_R");
        legL  = Achar(mapa, "Leg_L");

        // guarda a pose original (T/parado)
        if (hips)  { qHips = hips.localRotation;   posHips = hips.localPosition; }
        if (spine) qSpine = spine.localRotation;
        if (head)  qHead  = head.localRotation;
        if (armR)  qArmR  = armR.localRotation;
        if (armL)  qArmL  = armL.localRotation;
        if (legR)  qLegR  = legR.localRotation;
        if (legL)  qLegL  = legL.localRotation;
    }

    void OnEnable()
    {
        if (!dancarSoDeNoite) return;

        if (ciclo == null)
        {
#if UNITY_2023_1_OR_NEWER
            ciclo = FindFirstObjectByType<AstroDayNightCycle>();
#else
            ciclo = FindObjectOfType<AstroDayNightCycle>();
#endif
        }

        if (ciclo == null)
        {
            Debug.LogWarning($"[BonecoDanca] AstroDayNightCycle não encontrado em {name}; dançando sempre.");
            return;
        }

        ciclo.NightChanged += AoMudarNoite;
        dancando = ciclo.IsNight;   // já começa certo se a cena abrir de noite
    }

    void OnDisable()
    {
        if (ciclo != null) ciclo.NightChanged -= AoMudarNoite;
    }

    void AoMudarNoite(bool noite)
    {
        if (dancarSoDeNoite) dancando = noite;
    }

    Transform Achar(Dictionary<string, Transform> m, string nome)
    {
        if (m.TryGetValue(nome, out var t)) return t;
        Debug.LogWarning($"[BonecoDanca] Osso '{nome}' não encontrado em {name}.");
        return null;
    }

    void Update()
    {
        peso = Mathf.MoveTowards(peso, dancando ? 1f : 0f, suavizacao * Time.deltaTime);
        fase += Time.deltaTime * bpm / 60f;           // 1 unidade = 1 batida
        float k = peso * intensidade;

        float b  = fase * Mathf.PI * 2f;              // ciclo de 1 batida
        float b2 = b * 0.5f;                          // ciclo de 2 batidas (lado a lado)
        float lado = Mathf.Sin(b2);                   // -1..1 alterna esquerda/direita
        float quique = Mathf.Abs(Mathf.Sin(b2 * 1f)); // 0..1 pulinho a cada batida
        float sB = inverterBracos ? -1f : 1f;
        float sP = inverterPernas ? -1f : 1f;

        // valores (graus) por estilo
        float bracoZ, bracoX, pernaX, pernaZ, giroTronco, inclTronco, cabecaZ, cabecaX, altura, giroQuadril;
        switch (estilo)
        {
            case Estilo.Robô:
                float passo = Mathf.Round(Mathf.Sin(b2) * 2f) / 2f;      // movimentos "quadrados"
                bracoZ = 90f + 0f; bracoX = 0f;
                bracoZ = Mathf.Lerp(20f, 100f, (passo + 1f) * 0.5f);
                pernaX = 0f; pernaZ = 8f * passo;
                giroTronco = 35f * passo; inclTronco = 0f;
                cabecaZ = 0f; cabecaX = 0f; altura = 0f; giroQuadril = 0f;
                break;

            case Estilo.Pulo:
                bracoZ = 40f + 110f * quique; bracoX = 0f;
                pernaX = 0f; pernaZ = 12f * quique;
                giroTronco = 0f; inclTronco = -5f * quique;
                cabecaZ = 0f; cabecaX = 15f * quique; altura = 0.12f * quique; giroQuadril = 0f;
                break;

            case Estilo.Maluco:
                bracoZ = 90f + 70f * Mathf.Sin(b * 2f); bracoX = 50f * Mathf.Sin(b * 1.5f);
                pernaX = 45f * Mathf.Sin(b2 * 2f); pernaZ = 10f;
                giroTronco = 40f * Mathf.Sin(b); inclTronco = 10f * Mathf.Sin(b * 2f);
                cabecaZ = 25f * Mathf.Sin(b * 2f); cabecaX = 20f * Mathf.Sin(b);
                altura = 0.08f * quique; giroQuadril = 25f * Mathf.Sin(b);
                break;

            default: // Balanço
                bracoZ = 100f + 25f * Mathf.Sin(b);          // braços para cima batendo no ritmo
                bracoX = 0f;
                pernaX = 28f * lado;                          // passo de um lado pro outro
                pernaZ = 6f;
                giroTronco = 18f * lado;
                inclTronco = 6f * Mathf.Sin(b);
                cabecaZ = 12f * lado; cabecaX = 10f * Mathf.Sin(b);
                altura = 0.06f * quique;
                giroQuadril = 14f * -lado;
                break;
        }

        // Alternância: um braço sobe enquanto o outro desce (leve defasagem)
        float altBraco = (estilo == Estilo.Pulo) ? 1f : lado;
        float zR = Mathf.Lerp(10f, bracoZ, estilo == Estilo.Pulo ? 1f : 0.5f + 0.5f * altBraco);
        float zL = Mathf.Lerp(10f, bracoZ, estilo == Estilo.Pulo ? 1f : 0.5f - 0.5f * altBraco);

        // Aplica (mistura com a pose original pelo peso k)
        if (hips)
        {
            hips.localPosition = posHips + Vector3.up * altura * k;
            hips.localRotation = qHips * Quaternion.Euler(0f, giroQuadril * k, 0f);
        }
        if (spine) spine.localRotation = qSpine * Quaternion.Euler(inclTronco * k, giroTronco * k, 0f);
        if (head)  head.localRotation  = qHead  * Quaternion.Euler(cabecaX * k, -giroTronco * 0.5f * k, cabecaZ * k);

        // Braço R fica em -X, braço L em +X: Z positivo levanta o L, negativo levanta o R
        if (armL) armL.localRotation = qArmL * Quaternion.Euler(bracoX * k, 0f,  zL * k * sB);
        if (armR) armR.localRotation = qArmR * Quaternion.Euler(-bracoX * k, 0f, -zR * k * sB);

        if (legR) legR.localRotation = qLegR * Quaternion.Euler( pernaX * k * sP, 0f, -pernaZ * k);
        if (legL) legL.localRotation = qLegL * Quaternion.Euler(-pernaX * k * sP, 0f,  pernaZ * k);
    }

    // Atalhos para chamar por botão/UI/outros scripts
    public void Alternar() => dancando = !dancando;
    public void DefinirEstilo(int i) => estilo = (Estilo)Mathf.Clamp(i, 0, 3);
}