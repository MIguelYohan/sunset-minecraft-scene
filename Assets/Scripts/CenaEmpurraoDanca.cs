using System.Collections;
using UnityEngine;
using SunsetMinecraft;

/// <summary>
/// Cena: ao entardecer o PRETO empurra o MARROM do degrau para a grama,
/// o BRANCO olha e põe a mão na cabeça. Quando anoitece o marrom levanta
/// e os três dançam.
/// </summary>
public class CenaEmpurraoDanca : MonoBehaviour
{
    [Header("Personagens")]
    public Transform personagemPreto;    // Gustavo
    public Transform personagemMarrom;   // Pedro
    public Transform personagemBranco;   // Yohan

    [Header("Ciclo de dia e noite")]
    public AstroDayNightCycle ciclo;
    [Range(0f, 1f)] public float iniciarCenaEm = 0.45f;

    [Header("Pontos da cena")]
    [Tooltip("Onde o marrom cai na grama (Y = altura do chão).")]
    public Transform pontoGrama;
    [Tooltip("Opcional: onde o preto fica para empurrar. Vazio = calcula sozinho.")]
    public Transform pontoEmpurrao;
    public float distanciaAproximacao = 0.9f;

    [Header("Tempos (segundos)")]
    public float tempoAproximacao = 0.8f;
    public float tempoQueda = 0.9f;
    public float tempoLevantada = 1f;
    public float alturaDoArco = 0.6f;
    public float avancoDoEmpurrao = 0.4f;

    [Header("Ossos")]
    public string nomeBraco = "Arm_R";
    public string nomeCabeca = "Head";

    [Header("Poses (graus, somados à pose original do osso)")]
    [Tooltip("Braço do preto estendido para frente. Se for para trás, inverta o sinal do Y.")]
    public Vector3 bracoEmpurrando = new Vector3(0f, 80f, 0f);
    [Tooltip("Braço do branco levantado até a cabeça. Ajuste Y/Z se não encostar.")]
    public Vector3 maoNaCabeca = new Vector3(0f, 30f, -150f);
    public Vector3 cabecaOlhandoBaixo = new Vector3(35f, 0f, 0f);

    [Header("Queda do marrom")]
    [Tooltip("90 = cai de cara no chão, -90 = cai de costas.")]
    public float anguloQueda = 90f;
    [Tooltip("Sobe o corpo deitado para não afundar na grama.")]
    public float alturaCaido = 0.15f;

    BonecoDanca dancaPreto, dancaMarrom, dancaBranco;
    Transform bracoPreto, bracoBranco, cabecaBranco;
    Quaternion qBracoPreto, qBracoBranco, qCabecaBranco;

    Vector3 posInicialPreto, posInicialMarrom;
    Quaternion rotInicialPreto, rotInicialMarrom;
    bool cenaIniciada;

    void Start()
    {
        if (personagemPreto == null || personagemMarrom == null ||
            personagemBranco == null || ciclo == null || pontoGrama == null)
        {
            Debug.LogError("CenaEmpurraoDanca: faltam referências no Inspector (personagens, ciclo e pontoGrama).");
            enabled = false;
            return;
        }

        posInicialPreto = personagemPreto.position;
        posInicialMarrom = personagemMarrom.position;
        rotInicialPreto = personagemPreto.rotation;
        rotInicialMarrom = personagemMarrom.rotation;

        bracoPreto = EncontrarOsso(personagemPreto, nomeBraco);
        bracoBranco = EncontrarOsso(personagemBranco, nomeBraco);
        cabecaBranco = EncontrarOsso(personagemBranco, nomeCabeca);

        if (bracoPreto) qBracoPreto = bracoPreto.localRotation;
        if (bracoBranco) qBracoBranco = bracoBranco.localRotation;
        if (cabecaBranco) qCabecaBranco = cabecaBranco.localRotation;

        // Os três só dançam no final da cena
        dancaPreto = personagemPreto.GetComponent<BonecoDanca>();
        dancaMarrom = personagemMarrom.GetComponent<BonecoDanca>();
        dancaBranco = personagemBranco.GetComponent<BonecoDanca>();
        if (dancaPreto) dancaPreto.enabled = false;
        if (dancaMarrom) dancaMarrom.enabled = false;
        if (dancaBranco) dancaBranco.enabled = false;
    }

    void Update()
    {
        if (cenaIniciada) return;
        if (ciclo.DayFactor <= iniciarCenaEm)
        {
            cenaIniciada = true;
            StartCoroutine(ExecutarCena());
        }
    }

    IEnumerator ExecutarCena()
    {
        // Direção do empurrão: do marrom até a grama (sem componente vertical)
        Vector3 dirEmpurrao = pontoGrama.position - personagemMarrom.position;
        dirEmpurrao.y = 0f;
        dirEmpurrao = dirEmpurrao.sqrMagnitude > 0.001f ? dirEmpurrao.normalized : personagemMarrom.forward;

        // 1. Preto vai até a posição de empurrar
        Vector3 posEmpurrar = pontoEmpurrao != null
            ? pontoEmpurrao.position
            : personagemMarrom.position - dirEmpurrao * distanciaAproximacao;
        posEmpurrar.y = personagemPreto.position.y;

        Vector3 ate = posEmpurrar - personagemPreto.position;
        ate.y = 0f;
        if (ate.sqrMagnitude > 0.001f)
            yield return Girar(personagemPreto, Quaternion.LookRotation(ate), 0.3f);

        yield return Mover(personagemPreto, posEmpurrar, tempoAproximacao);
        yield return Girar(personagemPreto, Quaternion.LookRotation(dirEmpurrao), 0.3f);

        // 2. Estende o braço
        yield return GirarOsso(bracoPreto, qBracoPreto * Quaternion.Euler(bracoEmpurrando), 0.25f);
        yield return new WaitForSeconds(0.15f);

        // 3. Empurra: preto dá um passo e o marrom voa até a grama
        Vector3 destinoMarrom = pontoGrama.position + Vector3.up * alturaCaido;
        yield return Juntos(
            Mover(personagemPreto, posEmpurrar + dirEmpurrao * avancoDoEmpurrao, 0.3f),
            Queda(personagemMarrom, destinoMarrom, tempoQueda)
        );

        // 4. Branco olha para baixo e põe a mão na cabeça
        yield return Juntos(
            GirarOsso(cabecaBranco, qCabecaBranco * Quaternion.Euler(cabecaOlhandoBaixo), 0.5f),
            GirarOsso(bracoBranco, qBracoBranco * Quaternion.Euler(maoNaCabeca), 0.6f)
        );

        // 5. Preto abaixa o braço e volta ao lugar
        yield return GirarOsso(bracoPreto, qBracoPreto, 0.3f);
        yield return Mover(personagemPreto, posInicialPreto, 1f);
        yield return Girar(personagemPreto, rotInicialPreto, 0.4f);

        // 6. Espera anoitecer de vez
        yield return new WaitUntil(() => ciclo.IsNight);

        // 7. Marrom levanta
        Vector3 posLevantado = new Vector3(pontoGrama.position.x, pontoGrama.position.y, pontoGrama.position.z);
        yield return Levantar(personagemMarrom, posLevantado, rotInicialMarrom, tempoLevantada);

        // 8. Branco volta ao normal
        yield return Juntos(
            GirarOsso(cabecaBranco, qCabecaBranco, 0.4f),
            GirarOsso(bracoBranco, qBracoBranco, 0.4f)
        );

        // 9. Todos dançam
        if (dancaPreto) dancaPreto.enabled = true;
        if (dancaMarrom) dancaMarrom.enabled = true;
        if (dancaBranco) dancaBranco.enabled = true;

        Debug.Log("Todo mundo está dançando!");
    }

    // ---------- Animações ----------

    IEnumerator Juntos(params IEnumerator[] rotinas)
    {
        var lista = new Coroutine[rotinas.Length];
        for (int i = 0; i < rotinas.Length; i++) lista[i] = StartCoroutine(rotinas[i]);
        foreach (var c in lista) yield return c;
    }

    IEnumerator Mover(Transform alvo, Vector3 destino, float duracao)
    {
        Vector3 inicio = alvo.position;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(0.01f, duracao);
            alvo.position = Vector3.Lerp(inicio, destino, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t)));
            yield return null;
        }
        alvo.position = destino;
    }

    IEnumerator Girar(Transform alvo, Quaternion destino, float duracao)
    {
        Quaternion inicio = alvo.rotation;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(0.01f, duracao);
            alvo.rotation = Quaternion.Slerp(inicio, destino, Mathf.Clamp01(t));
            yield return null;
        }
        alvo.rotation = destino;
    }

    IEnumerator GirarOsso(Transform osso, Quaternion destino, float duracao)
    {
        if (osso == null) yield break;
        Quaternion inicio = osso.localRotation;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(0.01f, duracao);
            osso.localRotation = Quaternion.Slerp(inicio, destino, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t)));
            yield return null;
        }
        osso.localRotation = destino;
    }

    // Voa em arco do degrau até a grama, tombando no caminho
    IEnumerator Queda(Transform alvo, Vector3 destino, float duracao)
    {
        Vector3 inicio = alvo.position;
        Quaternion rotInicio = alvo.rotation;
        Quaternion rotFim = rotInicio * Quaternion.Euler(anguloQueda, 0f, 0f);
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(0.01f, duracao);
            float u = Mathf.Clamp01(t);

            Vector3 p = Vector3.Lerp(inicio, destino, u);
            p.y = Mathf.Lerp(inicio.y, destino.y, u * u) + Mathf.Sin(u * Mathf.PI) * alturaDoArco;

            alvo.position = p;
            alvo.rotation = Quaternion.Slerp(rotInicio, rotFim, u);
            yield return null;
        }
        alvo.position = destino;
        alvo.rotation = rotFim;
    }

    IEnumerator Levantar(Transform alvo, Vector3 destino, Quaternion rotFim, float duracao)
    {
        Vector3 inicio = alvo.position;
        Quaternion rotInicio = alvo.rotation;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(0.01f, duracao);
            float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
            alvo.position = Vector3.Lerp(inicio, destino, u);
            alvo.rotation = Quaternion.Slerp(rotInicio, rotFim, u);
            yield return null;
        }
        alvo.position = destino;
        alvo.rotation = rotFim;
    }

    Transform EncontrarOsso(Transform raiz, string nome)
    {
        foreach (Transform filho in raiz.GetComponentsInChildren<Transform>(true))
            if (filho.name == nome) return filho;

        Debug.LogWarning("Não encontrei o osso: " + nome + " em " + raiz.name);
        return null;
    }
}