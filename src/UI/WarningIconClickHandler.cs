using System;
using LoG.LBY.Game;
using UnityEngine;
using UnityEngine.EventSystems;

namespace JLOR.UI
{
    public class WarningIconClickHandler : MonoBehaviour, IPointerClickHandler
    {
        public HazardConfig? HazardConfig { get; set; }
        public CharacterTagConfig? CharacterTagConfig { get; set; }

        public void OnPointerClick(PointerEventData eventData)
        {
            try
            {
                if (eventData.button != PointerEventData.InputButton.Left)
                {
                    return;
                }

                if (HazardConfig != null)
                {
                    Patches.AlertCameraFollowManager.HandleHazardAlertClick(HazardConfig);
                }
                else if (CharacterTagConfig != null)
                {
                    Patches.AlertCameraFollowManager.HandleTagAlertClick(CharacterTagConfig);
                }
            }
            catch (Exception ex)
            {
                Plugin.LogError($"Error processing topbar alert click: {ex}");
            }
        }
    }
}
