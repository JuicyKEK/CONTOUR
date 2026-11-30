using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine.Playables;

namespace GBS
{
    public interface ICutsceneDirector
    {
        UniTask PlayAsync(PlayableAsset timeline, CancellationToken token);
    }
}

