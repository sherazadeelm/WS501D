// État réel de l'audio du navigateur. Unity fait avancer AudioSettings.dspTime même quand le navigateur
// garde l'audio suspendu (avant le premier clic ou la première touche) : on interroge donc directement le contexte Web Audio.
mergeInto(LibraryManager.library, {
  BrowserAudioRunning: function () {
    try {
      return (typeof WEBAudio !== "undefined" && WEBAudio.audioContext && WEBAudio.audioContext.state === "running") ? 1 : 0;
    } catch (e) { return 0; }
  }
});
