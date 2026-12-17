using UnityEngine;

namespace RoadsOfThePharaohs
{
    /// <summary>
    /// Audio controller backed exclusively by the 14 curated CC0 OGG clips in Resources/Audio/.
    /// </summary>
    public sealed class PharaohAudioManager : MonoBehaviour
    {
        private AudioSource _musicSource;
        private AudioSource _windSource;
        private AudioSource _waterSource;
        private AudioSource _bazaarSource;
        private AudioSource _sfxSource;
        private AudioSource _foleySource;

        private AudioClip _footstep1;
        private AudioClip _footstep2;
        private AudioClip _coinsClip;
        private AudioClip _cargoClip;
        private AudioClip _cartCreakClip;
        private AudioClip _boatWaterClip;
        private AudioClip _oarStrokeClip;
        private AudioClip _uiClickClip;
        private AudioClip _confirmOrderClip;
        private AudioClip _missionCompleteClip;

        private float _stepTimer;
        private float _cartTimer;
        private float _boatTimer;
        private bool _altToggle;

        private float _masterVol = 0.85f;
        private float _musicVol = 0.65f;
        private float _sfxVol = 0.85f;

        public bool IsMuted { get; private set; }
        public int LoadedClipsCount { get; private set; }

        public void Initialize()
        {
            if (FindObjectOfType<AudioListener>() == null)
            {
                var cam = Camera.main;
                if (cam != null) cam.gameObject.AddComponent<AudioListener>();
                else gameObject.AddComponent<AudioListener>();
            }

            _musicSource = CreateSource("BGM_Egyptian", true, 0.22f);
            _windSource = CreateSource("AMB_DesertWind", true, 0.13f);
            _waterSource = CreateSource("AMB_NileWater", true, 0.04f);
            _bazaarSource = CreateSource("AMB_CityBazaar", true, 0.05f);
            _sfxSource = CreateSource("SFX_OneShot", false, 0.72f);
            _foleySource = CreateSource("SFX_Foley", false, 0.55f);

            int loaded = 0;
            loaded += AssignLoop(_musicSource, "Audio/Music/ThemeNormalCivilization");
            loaded += AssignLoop(_windSource, "Audio/Ambience/DesertWind");
            loaded += AssignLoop(_waterSource, "Audio/Water/NileFlow");
            loaded += AssignLoop(_bazaarSource, "Audio/Settlement/CrowdMurmur");

            _footstep1 = LoadClip("Audio/Merchant/FootstepSand1", ref loaded);
            _footstep2 = LoadClip("Audio/Merchant/FootstepSand2", ref loaded);
            _coinsClip = LoadClip("Audio/Merchant/CoinsTrade", ref loaded);
            _cargoClip = LoadClip("Audio/Merchant/CargoLoad", ref loaded);
            _cartCreakClip = LoadClip("Audio/Merchant/CartCreak", ref loaded);
            _boatWaterClip = LoadClip("Audio/Merchant/BoatWater", ref loaded);
            _oarStrokeClip = LoadClip("Audio/Maritime/OarStroke", ref loaded);
            _uiClickClip = LoadClip("Audio/UI/ButtonSelect", ref loaded);
            _confirmOrderClip = LoadClip("Audio/UI/ConfirmOrder", ref loaded);
            _missionCompleteClip = LoadClip("Audio/Merchant/MissionComplete", ref loaded);
            LoadedClipsCount = loaded;

            Debug.Log($"[RoadsOfThePharaohsAudio] Loaded {LoadedClipsCount} curated CC0 audio clips.");
        }

        public void ApplySettings(GameSettingsData settings)
        {
            if (settings == null) return;
            _masterVol = settings.MasterVolume;
            _musicVol = settings.MusicVolume;
            _sfxVol = settings.SfxVolume;

            AudioListener.volume = IsMuted ? 0f : _masterVol;
            if (_musicSource != null) _musicSource.volume = 0.24f * _musicVol;
            if (_windSource != null) _windSource.volume = 0.13f * _sfxVol;
            if (_sfxSource != null) _sfxSource.volume = 0.78f * _sfxVol;
            if (_foleySource != null) _foleySource.volume = 0.60f * _sfxVol;
        }

        public void ToggleMute()
        {
            IsMuted = !IsMuted;
            AudioListener.volume = IsMuted ? 0f : _masterVol;
            PlayUiClick();
        }

        public void UpdateMovementAndAmbience(Vector3 pos, TransportMode mode, float speed, bool running)
        {
            float dt = UnityEngine.Time.deltaTime;

            if (_waterSource != null && _waterSource.clip != null)
            {
                float distRiver = pos.x < 42f ? (42f - pos.x) : (pos.x > 98f ? (pos.x - 98f) : 0f);
                float f = 1f - Mathf.Clamp01(distRiver / 55f);
                float target = (mode == TransportMode.SailingBoat ? 0.26f : Mathf.Lerp(0.02f, 0.22f, f)) * _sfxVol;
                _waterSource.volume = Mathf.Lerp(_waterSource.volume, target, 1f - Mathf.Exp(-4f * dt));
            }

            if (_bazaarSource != null && _bazaarSource.clip != null)
            {
                var nearest = KingdomCatalog.GetNearestCityByZ(pos.z);
                float dz = Mathf.Abs(pos.z - KingdomCatalog.GetCity(nearest).CenterZ);
                float townF = 1f - Mathf.Clamp01(dz / 48f);
                float target = Mathf.Lerp(0.01f, 0.13f, townF) * _sfxVol;
                _bazaarSource.volume = Mathf.Lerp(_bazaarSource.volume, target, 1f - Mathf.Exp(-4f * dt));
            }

            switch (mode)
            {
                case TransportMode.OnFoot:
                    if (speed > 0.6f)
                    {
                        _stepTimer -= dt;
                        if (_stepTimer <= 0f)
                        {
                            _stepTimer = running ? 0.29f : 0.43f;
                            PlayFoley(_altToggle ? _footstep2 : _footstep1, running ? 0.42f : 0.30f, 0.94f, 1.06f);
                            _altToggle = !_altToggle;
                        }
                    }
                    else _stepTimer = 0.06f;
                    break;

                case TransportMode.DrivingCart:
                    if (speed > 0.9f)
                    {
                        _cartTimer -= dt;
                        if (_cartTimer <= 0f)
                        {
                            _cartTimer = Mathf.Lerp(1.1f, 0.65f, Mathf.Clamp01(speed / 10f));
                            PlayFoley(_cartCreakClip, 0.34f, 0.90f, 1.05f);
                        }
                    }
                    else _cartTimer = 0.15f;
                    break;

                case TransportMode.SailingBoat:
                    if (speed > 0.8f)
                    {
                        _boatTimer -= dt;
                        if (_boatTimer <= 0f)
                        {
                            _boatTimer = 1.05f;
                            PlayFoley(_altToggle ? _boatWaterClip : _oarStrokeClip, 0.35f, 0.92f, 1.06f);
                            _altToggle = !_altToggle;
                        }
                    }
                    else _boatTimer = 0.2f;
                    break;
            }
        }

        public void PlayCoins() => PlayOneShot(_coinsClip, 0.60f, 0.96f, 1.04f);
        public void PlayCargoTransfer() => PlayOneShot(_cargoClip, 0.58f, 0.94f, 1.06f);
        public void PlayMountVehicle() => PlayOneShot(_cargoClip, 0.44f, 1.08f, 1.14f);
        public void PlayUiClick() => PlayOneShot(_uiClickClip, 0.35f, 0.98f, 1.02f);
        public void PlayWarning() => PlayOneShot(_uiClickClip, 0.48f, 0.74f, 0.80f);
        public void PlayArrivalConfirm() => PlayOneShot(_confirmOrderClip, 0.64f, 1f, 1f);
        public void PlayMissionComplete() => PlayOneShot(_missionCompleteClip, 0.72f, 1f, 1f);

        private AudioSource CreateSource(string name, bool loop, float vol)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = 0f;
            src.volume = vol;
            return src;
        }

        private static int AssignLoop(AudioSource src, string resourcePath)
        {
            var clip = Resources.Load<AudioClip>(resourcePath);
            if (clip == null) return 0;
            src.clip = clip;
            src.Play();
            return 1;
        }

        private static AudioClip LoadClip(string resourcePath, ref int loaded)
        {
            var clip = Resources.Load<AudioClip>(resourcePath);
            if (clip != null) loaded++;
            return clip;
        }

        private void PlayOneShot(AudioClip clip, float vol, float minP, float maxP)
        {
            if (clip == null || _sfxSource == null || IsMuted) return;
            _sfxSource.pitch = Random.Range(minP, maxP);
            _sfxSource.PlayOneShot(clip, vol);
        }

        private void PlayFoley(AudioClip clip, float vol, float minP, float maxP)
        {
            if (clip == null || _foleySource == null || IsMuted) return;
            _foleySource.pitch = Random.Range(minP, maxP);
            _foleySource.PlayOneShot(clip, vol);
        }
    }
}
