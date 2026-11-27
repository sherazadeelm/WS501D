// Retour au menu de la borne : la page du jeu est remplacée par celle du menu (même onglet).
mergeInto(LibraryManager.library, {
  ArcadeGoTo: function (urlPtr) {
    var url = UTF8ToString(urlPtr);
    window.location.href = url;
  }
});
