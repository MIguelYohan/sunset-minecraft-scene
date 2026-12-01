using System.Collections.Generic;
using UnityEngine;
using SunsetMinecraft;

/// <summary>
/// Faz a ovelha dançar girando os ossos Body, Head, Leg_FR, Leg_FL, Leg_BR, Leg_BL.
/// Coloque no objeto raiz do modelo importado (o que contém o osso "Root").
/// </summary>
public class OvelhaDanca : MonoBehaviour
{
    public enum Estilo { Balanço, Pulinho, Trote, Maluca }

    [Header("Ritmo")]
    public Estilo estilo = Estilo.Balanço;
    [Range(60, 200)] public float bpm = 120f;
    [Range(0f, 2f)] public float intensidade = 1f;
    public bool dancando = true;
    public float suavizacao = 6f;

    [Header("Dia / Noite")]
    [Tooltip("Se ligado, a ovelha só dança quando for noite (usa o AstroDayNightCycle da cena).")]
    public bool dancarSoDeNoite = true;
    [Tooltip("Deixe vazio para procurar o AstroDayNightCycle na cena automaticamente.")]
    public AstroDayNightCycle ciclo;

    [Header("Inverter se as patas balançarem ao contrário")]
    public bool inverterPatas = false;

    Transform body, head, fr, fl, br, bl;
    Quaternion qBody, qHead, qFR, qFL, qBR, qBL;
    Vector3 posBody;
    float peso, fase;

    void Awake()
    {
        var m = new Dictionary<string, Transform>();
        foreach (var t in GetComponentsInChildren<Transform>(true)) m[t.name] = t;

        body = Achar(m, "Body");   head = Achar(m, "Head");
        fr = Achar(m, "Leg_FR");   fl = Achar(m, "Leg_FL");
        br = Achar(m, "Leg_BR");   bl = Achar(m, "Leg_BL");

        if (body) { qBody = body.localRotation; posBody = body.localPosition; }
        if (head) qHead = head.localRotation;
        if (fr) qFR = fr.localRotation;
        if (fl) qFL = fl.localRotation;
        if (br) qBR = br.localRotation;
        if (bl) qBL = bl.localRotation;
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
            Debug.LogWarning($"[OvelhaDanca] AstroDayNightCycle não encontrado em {name}; dançando sempre.");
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

    Transform Achar(Dictionary<string, Transform> m, string n)
    {
        if (m.TryGetValue(n, out var t)) return t;
        Debug.LogWarning($"[OvelhaDanca] Osso '{n}' não encontrado em {name}.");
        return null;
    }

    void Update()
    {
        peso = Mathf.MoveTowards(peso, dancando ? 1f : 0f, suavizacao * Time.deltaTime);
        fase += Time.deltaTime * bpm / 60f;
        float k = peso * intensidade;

        float b   = fase * Mathf.PI * 2f;        // 1 ciclo por batida
        float b2  = b * 0.5f;                    // 1 ciclo a cada 2 batidas
        float lado   = Mathf.Sin(b2);            // -1..1
        float quique = Mathf.Abs(Mathf.Sin(b2)); // 0..1 a cada batida
        float s = inverterPatas ? -1f : 1f;

        float altura, rolar, arfar, giroCorpo;          // corpo
        float cabX, cabY, cabZ;                         // cabeça
        float diagA, diagB, frente;                     // patas (diagA: FR+BL, diagB: FL+BR)

        switch (estilo)
        {
            case Estilo.Pulinho:
                altura = 0.18f * quique; rolar = 0f; arfar = -8f * quique; giroCorpo = 0f;
                cabX = 20f * quique; cabY = 0f; cabZ = 0f;
                diagA = diagB = 25f * quique; frente = 0f;
                break;

            case Estilo.Trote:  // anda parado: patas em diagonal
                altura = 0.03f * quique; rolar = 3f * lado; arfar = 0f; giroCorpo = 6f * lado;
                cabX = 8f * Mathf.Sin(b); cabY = 0f; cabZ = 0f;
                diagA = 40f * Mathf.Sin(b2 * 2f); diagB = -diagA; frente = 0f;
                break;

            case Estilo.Maluca:
                altura = 0.1f * quique; rolar = 15f * Mathf.Sin(b); arfar = 12f * Mathf.Sin(b * 1.5f);
                giroCorpo = 35f * Mathf.Sin(b);
                cabX = 30f * Mathf.Sin(b * 2f); cabY = 50f * Mathf.Sin(b); cabZ = 20f * Mathf.Sin(b * 2f);
                diagA = 45f * Mathf.Sin(b2 * 2f); diagB = 45f * Mathf.Sin(b2 * 2f + 2f); frente = 0f;
                break;

            default: // Balanço
                altura = 0.05f * quique; rolar = 8f * lado; arfar = 3f * Mathf.Sin(b); giroCorpo = 12f * lado;
                cabX = 12f * Mathf.Sin(b); cabY = 18f * lado; cabZ = 10f * -lado;
                diagA = 22f * lado; diagB = -22f * lado; frente = 0f;
                break;
        }

        if (body)
        {
            body.localPosition = posBody + Vector3.up * altura * k;
            // arfar = inclina para frente/trás (X), rolar = inclina de lado (Z), giro = vira (Y)
            body.localRotation = qBody * Quaternion.Euler(arfar * k, giroCorpo * k, rolar * k);
        }
        if (head) head.localRotation = qHead * Quaternion.Euler(cabX * k, cabY * k, cabZ * k);

        // Patas balançam em X (frente/trás). FR e BL andam juntas; FL e BR juntas.
        if (fr) fr.localRotation = qFR * Quaternion.Euler( diagA * k * s, 0f, 0f);
        if (bl) bl.localRotation = qBL * Quaternion.Euler( diagA * k * s, 0f, 0f);
        if (fl) fl.localRotation = qFL * Quaternion.Euler( diagB * k * s, 0f, 0f);
        if (br) br.localRotation = qBR * Quaternion.Euler( diagB * k * s, 0f, 0f);
    }

    public void Alternar() => dancando = !dancando;
    public void DefinirEstilo(int i) => estilo = (Estilo)Mathf.Clamp(i, 0, 3);
}