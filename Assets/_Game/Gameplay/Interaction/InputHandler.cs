using UnityEngine;

namespace PixelFlow.Architecture.Gameplay.Interaction
{
    public class InputHandler : MonoBehaviour
    {
        [SerializeField] private PixelFlowInputManager inputManager;

        private void Reset()
        {
            inputManager ??= GetComponent<PixelFlowInputManager>();
        }
    }
}
