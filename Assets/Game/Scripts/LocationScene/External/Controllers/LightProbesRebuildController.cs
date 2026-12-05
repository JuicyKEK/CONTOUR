using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.LocationScene.External.Controllers
{
    /// <summary>
    /// Перестраивает сетку световых проб (тетраэдризацию) после аддитивной загрузки и выгрузки сцен. Лежит в сцене
    /// ядра игры и работает всю игру.
    ///
    /// По этой сетке Unity выбирает, какие пробы освещают динамический объект: монстра, открывающуюся дверь, предмет.
    /// Сцены локаций и переходов LocationSceneController грузит и выгружает аддитивно - пробы этих сцен Unity сам
    /// добавляет и убирает, а сетку не перестраивает: без перестройки пробы догруженной сцены не используются и
    /// объекты в ней освещаются пробами других сцен. О том, что пробы загрузились или выгрузились, Unity сообщает
    /// событием LightProbes.needsRetetrahedralization (SceneManager.sceneLoaded для этого не годится: данные проб к
    /// нему могут быть ещё не готовы).
    ///
    /// Перестройка (LightProbes.TetrahedralizeAsync, в фоновом потоке) начинается в ближайшем CustomUpdate: события,
    /// пришедшие до него (выгрузилась одна сцена, догрузилась другая), дают одну перестройку. Стартовые сцены
    /// LocationGameStarter грузит ещё до запуска бинов ядра, поэтому на старте сетка перестраивается один раз и без
    /// события.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(5)]
    public class LightProbesRebuildController : MonoBehaviour, ISequence, IUpdateSequence
    {
        [Tooltip("Писать в консоль, когда сетка световых проб перестроена и сколько в ней проб.")]
        [SerializeField] private bool m_LogRebuilds = true;

        private bool m_IsRebuildNeeded;

        public void MethodInit()
        {
            LightProbes.needsRetetrahedralization += OnNeedsRetetrahedralization;
            LightProbes.tetrahedralizationCompleted += OnTetrahedralizationCompleted;

            // Стартовые сцены уже загружены, их событий контроллер не слышал.
            m_IsRebuildNeeded = true;
        }

        public void MethodStart()
        {
        }

        public void CustomUpdate()
        {
            if (!m_IsRebuildNeeded)
            {
                return;
            }

            m_IsRebuildNeeded = false;
            LightProbes.TetrahedralizeAsync();
        }

        private void OnDestroy()
        {
            LightProbes.needsRetetrahedralization -= OnNeedsRetetrahedralization;
            LightProbes.tetrahedralizationCompleted -= OnTetrahedralizationCompleted;
        }

        private void OnNeedsRetetrahedralization()
        {
            m_IsRebuildNeeded = true;
        }

        private void OnTetrahedralizationCompleted()
        {
            if (!m_LogRebuilds)
            {
                return;
            }

            var lightProbes = LightmapSettings.lightProbes;

            Debug.Log(lightProbes != null
                ? $"[LightProbes] сетка световых проб перестроена: проб {lightProbes.count}, ячеек {lightProbes.cellCount}"
                : "[LightProbes] сетка световых проб перестроена: проб нет", this);
        }
    }
}
