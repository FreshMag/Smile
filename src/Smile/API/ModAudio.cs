using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FMOD;
using FMOD.Studio;
using FMODUnity;
using UnityEngine;

namespace Smile.API
{
    /// <summary>
    /// Suoni e musica. Il gioco usa FMOD; i file delle mod (wav, ogg, mp3, flac) passano dallo stesso motore
    /// e seguono i volumi scelti nelle opzioni.
    /// </summary>
    public sealed class ModAudio
    {
        private readonly ModContext context;
        internal ModAudio(ModContext context) { this.context = context; }

        /// <summary>Suona un file della mod (percorso dentro <c>assets/</c>).</summary>
        /// <returns>Suono in corso, da fermare con <see cref="PlayingSound.Stop"/>.</returns>
        public PlayingSound Play(string file, float volume = 1f, bool loop = false)
        {
            var sound = AudioSystem.Start(AudioSystem.Load(context, file), volume, loop, false);
            if (loop) context.OnUndo(sound.Stop);
            return sound;
        }

        /// <summary>Suona un evento del gioco, es. <c>event:/ui/on</c>.</summary>
        public void PlayGameSound(string eventPath, Vector3? position = null)
        {
            if (position.HasValue) Game.Sound.PlayOneShotAt(eventPath, position.Value);
            else Game.Sound.PlayOneShot(eventPath);
        }

        /// <summary>
        /// Usa un file della mod al posto di un suono o di una musica del gioco.
        /// Stesso effetto senza codice: <c>assets/replace/sounds/ui/on.wav</c> sostituisce <c>event:/ui/on</c>.
        /// </summary>
        public void Replace(string eventPath, string file, float volume = 1f)
        {
            var entry = new AudioSystem.Replacement
            {
                Owner = context,
                Path = eventPath,
                File = AudioSystem.Load(context, file),
                Volume = volume,
                Music = eventPath.StartsWith("event:/music/"),
                // Musiche e suoni continui ricominciano finché il gioco non li ferma.
                Loop = eventPath.StartsWith("event:/music/") && !eventPath.Contains("sting")
                       || eventPath.StartsWith("event:/atmos/") || eventPath.EndsWith("_loop"),
            };
            AudioSystem.Add(entry);
            context.OnUndo(() => AudioSystem.Remove(entry));
        }

        /// <summary>Aggiunge un brano a quelli che si alternano durante le partite.</summary>
        /// <param name="onlyMods">Se vero, le musiche originali vengono saltate finché la mod è attiva.</param>
        public void AddMatchMusic(string file, float volume = 1f, bool onlyMods = false)
        {
            var track = new AudioSystem.Replacement
            {
                Owner = context, Path = file, File = AudioSystem.Load(context, file),
                Volume = volume, Loop = true, Music = true, OnlyMods = onlyMods,
            };
            AudioSystem.AddTrack(track);
            context.OnUndo(() => AudioSystem.RemoveTrack(track));
        }
    }

    /// <summary>Un file della mod in riproduzione.</summary>
    public sealed class PlayingSound
    {
        internal AudioSystem.AudioFile File;
        internal Channel Channel;
        internal float BaseVolume;
        internal bool Music;
        internal EventInstance Source;
        internal bool FollowsSource;

        /// <summary>Volume da 0 a 1, prima di quello scelto nelle opzioni.</summary>
        public float Volume { get => BaseVolume; set { BaseVolume = value; Refresh(); } }
        public bool IsPlaying => Channel.isPlaying(out bool playing) == RESULT.OK && playing;
        public void Stop() => Channel.stop();
        public void SetPitch(float pitch) => Channel.setPitch(pitch);

        internal void Refresh()
        {
            var options = Game.Settings != null ? Game.Settings.GameOptions : null;
            float user = options == null ? 1f : (Music ? options.musicVolume : options.sfxVolume) / 10f;
            Channel.setVolume(BaseVolume * user);
        }
    }

    internal static class AudioSystem
    {
        internal sealed class Replacement
        {
            public ModContext Owner;
            public string Path;
            public AudioFile File;
            public float Volume;
            public bool Loop, Music, OnlyMods;
        }

        private static readonly Dictionary<string, AudioFile> files = new Dictionary<string, AudioFile>();
        private static readonly List<Replacement> replacements = new List<Replacement>();
        private static readonly List<Replacement> tracks = new List<Replacement>();
        private static readonly Dictionary<Guid, Replacement> byGuid = new Dictionary<Guid, Replacement>();
        private static readonly List<PlayingSound> playing = new List<PlayingSound>();
        private static bool guidsReady;
        private static Replacement nextTrack;

        public static int PlayingCount => playing.Count;

        public static void Install()
        {
            GameHooks.After(typeof(RuntimeManager), "CreateInstance", typeof(AudioSystem), nameof(AfterCreateInstance), new[] { typeof(Guid) });
            GameHooks.Before(typeof(AudioManager), "PlayGameplayMusic", typeof(AudioSystem), nameof(BeforeGameplayMusic));
            GameHooks.After(typeof(AudioManager), "PlayGameplayMusic", typeof(AudioSystem), nameof(AfterGameplayMusic));
        }

        /// <summary>File di una mod. FMOD lo apre al primo uso: le mod si attivano prima che il motore audio sia pronto.</summary>
        internal sealed class AudioFile
        {
            private readonly string path;
            private bool open;
            private Sound sound;

            public AudioFile(string path) { this.path = path; }

            public Sound Sound
            {
                get
                {
                    if (open) return sound;
                    // I file grandi (musiche) vengono letti durante l'ascolto, quelli piccoli tenuti in memoria.
                    bool stream = new FileInfo(path).Length > 1024 * 1024;
                    var mode = MODE._2D | MODE.LOOP_OFF | (stream ? MODE.CREATESTREAM : MODE.CREATESAMPLE);
                    var result = RuntimeManager.CoreSystem.createSound(path, mode, out sound);
                    if (result != RESULT.OK) throw new InvalidDataException("Audio non leggibile (" + result + "): " + Path.GetFileName(path));
                    open = true;
                    return sound;
                }
            }
        }

        public static AudioFile Load(ModContext context, string file)
        {
            string path = context.Assets.PathOf(file);
            if (!files.TryGetValue(path, out var audio)) files[path] = audio = new AudioFile(path);
            return audio;
        }

        public static PlayingSound Start(AudioFile file, float volume, bool loop, bool music)
        {
            var result = RuntimeManager.CoreSystem.playSound(file.Sound, default(ChannelGroup), true, out var channel);
            if (result != RESULT.OK) throw new InvalidOperationException("Riproduzione non riuscita: " + result);
            channel.setMode(loop ? MODE.LOOP_NORMAL : MODE.LOOP_OFF);
            channel.setLoopCount(loop ? -1 : 0);
            var p = new PlayingSound { File = file, Channel = channel, BaseVolume = volume, Music = music };
            p.Refresh();
            channel.setPaused(false);
            playing.Add(p);
            return p;
        }

        // ---- Sostituzioni ----

        public static void Add(Replacement r) { replacements.Add(r); guidsReady = false; }
        public static void AddTrack(Replacement track) => tracks.Add(track);

        public static void Remove(Replacement r)
        {
            replacements.Remove(r);
            guidsReady = false;
            StopAll(r.File);
        }

        public static void RemoveTrack(Replacement track)
        {
            tracks.Remove(track);
            StopAll(track.File);
        }

        /// <summary>Ferma un file e ridà voce all'evento originale che copriva.</summary>
        private static void StopAll(AudioFile file)
        {
            foreach (var p in playing)
            {
                if (p.File != file || !p.IsPlaying) continue;
                p.Stop();
                if (p.FollowsSource && p.Source.isValid()) p.Source.setVolume(1f);
            }
        }

        private static void BuildGuids()
        {
            byGuid.Clear();
            guidsReady = true;
            // Nell'ordine di caricamento: l'ultima mod vince.
            foreach (var r in replacements)
            {
                if (RuntimeManager.StudioSystem.lookupID(r.Path, out Guid id) == RESULT.OK) byGuid[id] = r;
                else r.Owner.Log.Warn("Suono del gioco inesistente: " + r.Path);
            }
        }

        private static void AfterCreateInstance(Guid guid, EventInstance __result)
        {
            if (nextTrack != null)
            {
                var track = nextTrack;
                nextTrack = null;
                Cover(__result, track);
                return;
            }
            if (replacements.Count == 0) return;
            if (!guidsReady) BuildGuids();
            if (byGuid.TryGetValue(guid, out var r)) Cover(__result, r);
        }

        /// <summary>
        /// L'evento originale resta attivo ma muto: così il gioco continua a controllarlo (pause, fine round...)
        /// e il file della mod ne segue la durata.
        /// </summary>
        private static void Cover(EventInstance source, Replacement r)
        {
            if (!source.isValid()) return;
            try
            {
                var p = Start(r.File, r.Volume, r.Loop, r.Music);
                p.Source = source;
                p.FollowsSource = r.Loop;
                source.setVolume(0f);
            }
            catch (Exception e) when (e is InvalidOperationException || e is IOException || e is InvalidDataException)
            {
                r.Owner.Log.Error(r.Path + ": " + e.Message);
            }
        }

        private static void BeforeGameplayMusic(AudioManager __instance)
        {
            nextTrack = null;
            if (tracks.Count == 0) return;
            int vanilla = tracks.Any(t => t.OnlyMods) ? 0 : __instance.gameplayMusicPlaylist.Count;
            int pick = UnityEngine.Random.Range(0, tracks.Count + vanilla);
            // PlayGameplayMusic ferma le musiche e poi crea un solo evento: quello del brano.
            if (pick < tracks.Count) nextTrack = tracks[pick];
        }

        private static void AfterGameplayMusic() => nextTrack = null;

        public static void Update()
        {
            for (int i = playing.Count - 1; i >= 0; i--)
            {
                var p = playing[i];
                if (!p.IsPlaying) { playing.RemoveAt(i); continue; }
                if (p.FollowsSource)
                {
                    var state = PLAYBACK_STATE.STOPPED;
                    bool alive = p.Source.isValid() && p.Source.getPlaybackState(out state) == RESULT.OK
                                 && state != PLAYBACK_STATE.STOPPING && state != PLAYBACK_STATE.STOPPED;
                    // Un evento appena creato risulta fermo finché il gioco non lo avvia.
                    if (!alive && p.Channel.getPosition(out uint ms, TIMEUNIT.MS) == RESULT.OK && ms > 250) { p.Stop(); continue; }
                    if (alive && p.Source.getPaused(out bool paused) == RESULT.OK) p.Channel.setPaused(paused);
                }
                p.Refresh();
            }
        }
    }
}
