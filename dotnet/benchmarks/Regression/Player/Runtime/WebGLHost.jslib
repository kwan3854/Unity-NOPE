// WebGLHost.cs's calls into the page that runs a WebGL player (#214). The page (tools/headtohead.py players-run
// --browser) defines window.nopeHost before it starts the player: args (the options), buildFacts (the text of
// StreamingAssets/regression-build.txt, or null), save(path, text) and exit(code, mainLoop).
mergeInto(LibraryManager.library, {
  NopeWebArgs: function () {
    var host = typeof window !== 'undefined' ? window.nopeHost : null;
    var text = host && host.args ? host.args.join('\n') : '';
    var size = lengthBytesUTF8(text) + 1;
    var buffer = _malloc(size);
    stringToUTF8(text, buffer, size);
    return buffer;
  },

  NopeWebBuildFacts: function () {
    var host = typeof window !== 'undefined' ? window.nopeHost : null;
    if (!host || typeof host.buildFacts !== 'string') return 0;
    var size = lengthBytesUTF8(host.buildFacts) + 1;
    var buffer = _malloc(size);
    stringToUTF8(host.buildFacts, buffer, size);
    return buffer;
  },

  NopeWebSave: function (path, text) {
    window.nopeHost.save(UTF8ToString(path), UTF8ToString(text));
  },

  // EM_TIMING_SETIMMEDIATE (2): the next frame runs as soon as the event loop lets it, not at the display's rate.
  NopeWebUncappedFrames__deps: ['emscripten_set_main_loop_timing'],
  NopeWebUncappedFrames: function () {
    _emscripten_set_main_loop_timing(2, 1);
  },

  NopeWebExit__deps: ['$Browser'],
  NopeWebExit: function (code) {
    var loop = Browser.mainLoop || {};
    window.nopeHost.exit(code, { timingMode: loop.timingMode, timingValue: loop.timingValue });
  },
});
