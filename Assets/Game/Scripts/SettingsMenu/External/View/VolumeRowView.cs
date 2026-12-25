using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Scripts.SettingsMenu.View
{
    /// <summary>
    /// Ползунок громкости с числом в процентах.
    /// </summary>
    public class VolumeRowView : MonoBehaviour
    {
        [SerializeField] private Slider m_Slider;
        [SerializeField] private TMP_Text m_Value;

        private readonly CompositeDisposable m_Disposables = new();

        public void Bind(ReactiveProperty<float> volume)
        {
            volume
                .Subscribe(Show)
                .AddTo(m_Disposables);

            m_Slider.onValueChanged.AddListener(value => volume.Value = value);
        }

        private void Show(float volume)
        {
            m_Slider.SetValueWithoutNotify(volume);
            m_Value.text = $"{Mathf.RoundToInt(volume * 100f)} %";
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
        }
    }
}
