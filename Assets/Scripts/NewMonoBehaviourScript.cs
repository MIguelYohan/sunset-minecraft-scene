using System.Collections;
using UnityEngine;
using SunsetMinecraft;

/// <summary>
/// Faz o Papai Noel cruzar o céu de relance quando anoitece.
/// Usa o AstroDayNightCycle: quando a noite começa, espera um tempinho e faz
/// o Papai Noel voar de um ponto ao outro; quando amanhece, ele some.
///
/// Como usar:
///  1) Ponha este script em qualquer objeto (pode ser o próprio Papai Noel
///     ou um objeto vazio, tipo "PapaiNoelManager").
///  2) Se o script NÃO estiver no Papai Noel, arraste o Papai Noel para o campo "Papai Noel".
///  3) Ajuste o trajeto: arraste dois objetos vazios para "Ponto Inicio" e "Ponto Fim"
///     (ou mexa nos valores de Inicio/Fim). Selecione o objeto para ver a linha amarela na Scene.
///  4) Clique com o botão direito no título do componente > "Testar passagem agora" (em Play).
/// </summary>
public class PapaiNoelVoador : MonoBehaviour
{
    [Header("Referências")]
    [Tooltip("O Papai Noel que vai voar. Se vazio, usa este mesmo objeto.")]
    public Transform papaiNoel;
    [Tooltip("Deixe vazio para procurar o AstroDayNightCycle na cena automaticamente.")]
    public AstroDayNightCycle ciclo;

    [Header("Trajeto")]
    [Tooltip("Opcional: objeto que marca onde o voo começa (tem prioridade sobre 'Inicio').")]
    public Transform pontoInicio;
    [Tooltip("Opcional: objeto que marca onde o voo termina (tem prioridade sobre 'Fim').")]
    public Transform pontoFim;
    [Tooltip("Posição no mundo onde o voo começa (usado se 'Ponto Inicio' estiver vazio).")]
    public Vector3 inicio = new Vector3(-60f, 25f, 40f);
    [Tooltip("Posição no mundo onde o voo termina (usado se 'Ponto Fim' estiver vazio).")]
    public Vector3 fim = new Vector3(60f, 30f, 40f);
    [Tooltip("Segundos para cruzar o céu. Menor = mais ligeiro.")]
    [Min(0.5f)] public float duracaoVoo = 8f;
    [Tooltip("Vira o Papai Noel na direção em que ele está voando.")]
    public bool olharParaDestino = true;
    [Tooltip("Se ele passar de lado ou de costas, corrija aqui (ex.: Y = 90 ou -90).")]
    public Vector3 ajusteRotacao = Vector3.zero;
    [Tooltip("Uma passagem vai da esquerda pra direita, a outra volta.")]
    public bool alternarDirecao = true;

    [Header("Balanço leve")]
    [Tooltip("Quanto ele sobe e desce enquanto voa.")]
    public float balancoAltura = 0.8f;
    [Tooltip("Quantas oscilações por segundo.")]
    public float balancoVelocidade = 0.6f;

    [Header("Quando passa")]
    [Min(1)] public int passagensPorNoite = 1;
    [Tooltip("Espera aleatória (mín, máx) em segundos antes de cada passagem, contada a partir do começo da noite.")]
    public Vector2 esperaAntes = new Vector2(5f, 25f);

    Renderer[] renderers;
    TrailRenderer[] trails;
    Coroutine rotina;
    bool indo = true;

    void Awake()
    {
        if (papaiNoel == null) papaiNoel = transform;
        renderers = papaiNoel.GetComponentsInChildren<Renderer>(true);
        trails = papaiNoel.GetComponentsInChildren<TrailRenderer>(true);
        Mostrar(false);
    }

    void OnEnable()
    {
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
            Debug.LogWarning($"[PapaiNoelVoador] AstroDayNightCycle não encontrado em {name}; o Papai Noel não vai aparecer.");
            return;
        }

        ciclo.NightChanged += AoMudarNoite;
        AoMudarNoite(ciclo.IsNight);   // se a cena abrir de noite, já agenda a passagem
    }

    void OnDisable()
    {
        if (ciclo != null) ciclo.NightChanged -= AoMudarNoite;
        rotina = null;                 // o Unity já para as corrotinas ao desativar
        Mostrar(false);
    }

    void AoMudarNoite(bool noite)
    {
        if (rotina != null) { StopCoroutine(rotina); rotina = null; }
        Mostrar(false);                // amanheceu (ou anoiteceu): recomeça do zero
        if (noite) rotina = StartCoroutine(RotinaDaNoite());
    }

    IEnumerator RotinaDaNoite()
    {
        for (int i = 0; i < passagensPorNoite; i++)
        {
            float espera = Random.Range(Mathf.Min(esperaAntes.x, esperaAntes.y),
                                        Mathf.Max(esperaAntes.x, esperaAntes.y));
            yield return new WaitForSeconds(espera);
            yield return StartCoroutine(Voar());
        }
        rotina = null;
    }

    IEnumerator Voar()
    {
        Vector3 pInicio = pontoInicio ? pontoInicio.position : inicio;
        Vector3 pFim = pontoFim ? pontoFim.position : fim;

        Vector3 a = indo ? pInicio : pFim;
        Vector3 b = indo ? pFim : pInicio;
        if (alternarDirecao) indo = !indo;

        Vector3 dir = b - a;
        Quaternion rot = papaiNoel.rotation;
        if (olharParaDestino && dir.sqrMagnitude > 0.0001f)
            rot = Quaternion.LookRotation(dir.normalized) * Quaternion.Euler(ajusteRotacao);

        papaiNoel.SetPositionAndRotation(a, rot);
        Mostrar(true);

        float t = 0f;       // 0..1 ao longo do trajeto
        float tempo = 0f;   // segundos de voo (para o balanço)
        while (t < 1f)
        {
            float dt = Time.deltaTime;
            t += dt / duracaoVoo;
            tempo += dt;

            Vector3 p = Vector3.Lerp(a, b, Mathf.Clamp01(t));
            p.y += Mathf.Sin(tempo * balancoVelocidade * Mathf.PI * 2f) * balancoAltura;
            papaiNoel.position = p;
            yield return null;
        }

        Mostrar(false);
    }

    void Mostrar(bool visivel)
    {
        if (renderers == null) return;
        foreach (var r in renderers) if (r) r.enabled = visivel;
        if (visivel && trails != null) foreach (var tr in trails) if (tr) tr.Clear();
    }

    // Botão direito no componente (em Play) para ver a passagem sem esperar a noite
    [ContextMenu("Testar passagem agora")]
    void TestarAgora()
    {
        if (!Application.isPlaying || !isActiveAndEnabled) return;
        if (rotina != null) StopCoroutine(rotina);
        rotina = StartCoroutine(Teste());
    }

    IEnumerator Teste()
    {
        yield return StartCoroutine(Voar());
        rotina = null;
    }

    void OnDrawGizmosSelected()
    {
        Vector3 a = pontoInicio ? pontoInicio.position : inicio;
        Vector3 b = pontoFim ? pontoFim.position : fim;
        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(a, b);
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(a, 1.5f);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(b, 1.5f);
    }
}