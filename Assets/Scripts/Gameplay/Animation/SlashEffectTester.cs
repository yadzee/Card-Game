using UnityEngine;

namespace Gameplay.Animation
{
    public class SlashEffectTester : MonoBehaviour
    {
        [SerializeField] private SlashEffect slashEffectPrefab;

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.F9))
            {
                Instantiate(
                    slashEffectPrefab,
                    transform.position,
                    Quaternion.identity
                );
            }
        }
    }
}