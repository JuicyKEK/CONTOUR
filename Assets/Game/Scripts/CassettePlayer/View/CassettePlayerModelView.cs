using Game.Scripts.Instructions.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

/// <summary>
/// 3D-модель кассетного плеера в руках игрока. Видна, пока открыта панель плеера (<see cref="ICassettePlayer.IsOpen"/>);
/// при появлении проигрывает анимацию.
/// </summary>
[JDIMonoController]
[SequenceParticipant(122)]
public class CassettePlayerModelView : MonoBehaviour, ISequence
{
    [SerializeField] private Animator anim;

    // В сцене может не быть плеера (MovementTestScene) - модель тогда остаётся выключенной.
    [Inject(IsOptional = true)] private ICassettePlayer m_Player;

    private readonly CompositeDisposable m_Disposables = new();

    public void MethodInit()
    {
        m_Player?.IsOpen
            .Subscribe(SetVisible)
            .AddTo(m_Disposables);
    }

    public void MethodStart()
    {
    }

    private void SetVisible(bool isVisible)
    {
        gameObject.SetActive(isVisible);
    }

    private void OnEnable()
    {
        if (anim != null)
        {
            anim.Play("CassetPlayer", -1, 0f);
        }
    }

    private void OnDestroy()
    {
        m_Disposables.Dispose();
    }
}
