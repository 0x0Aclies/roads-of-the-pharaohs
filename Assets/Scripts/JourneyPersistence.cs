using UnityEngine;

namespace RoadsOfThePharaohs
{
    /// <summary>
    /// Persists and restores active journey state (money, cargo holds, mission states, and world transforms)
    /// using PlayerPrefs JSON so Main Menu Continue Journey genuinely resumes the saved state.
    /// </summary>
    public static class JourneyPersistence
    {
        private const string SavePrefKey = "ROTP_JourneySave_v1";

        public static bool HasSavedJourney()
        {
            return !string.IsNullOrEmpty(PlayerPrefs.GetString(SavePrefKey, string.Empty));
        }

        public static void SaveJourney(
            PharaohRoadSession session,
            Vector3 playerPos, float playerYaw,
            Vector3 cartPos, float cartYaw,
            Vector3 boatPos, float boatYaw,
            PharaohGuideEngine guide = null)
        {
            if (session == null) return;
            var snap = session.ExportSnapshot(
                playerPos.x, playerPos.y, playerPos.z, playerYaw,
                cartPos.x, cartPos.y, cartPos.z, cartYaw,
                boatPos.x, boatPos.y, boatPos.z, boatYaw);
            guide?.WriteToSnapshot(snap);
            PlayerPrefs.SetString(SavePrefKey, JsonUtility.ToJson(snap));
            PlayerPrefs.Save();
        }

        public static bool TryLoadJourney(out SessionSnapshot snapshot)
        {
            snapshot = null;
            string raw = PlayerPrefs.GetString(SavePrefKey, string.Empty);
            if (string.IsNullOrEmpty(raw)) return false;
            try
            {
                snapshot = JsonUtility.FromJson<SessionSnapshot>(raw);
                return snapshot != null && snapshot.MissionIds != null && snapshot.MissionIds.Length > 0;
            }
            catch
            {
                snapshot = null;
                return false;
            }
        }

        public static void ClearSave()
        {
            PlayerPrefs.DeleteKey(SavePrefKey);
            PlayerPrefs.Save();
        }
    }
}
