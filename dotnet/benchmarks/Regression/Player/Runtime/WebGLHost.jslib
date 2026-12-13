// WebGLHost.cs's calls into the page that runs a WebGL player (#214). The page (tools/headtohead.py players-run
// --browser) defines window.nopeHost before it starts the player: args (the options), buildFacts (the text of
// StreamingAssets/regression-build.txt, or null), save(path, text, mainLoop) and exit(code, mainLoop). Both pass the
// timing the main loop runs with at that moment; the page keeps the one of the save, the end of the measured work.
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

  NopeWebSave__deps: ['$Browser'],
  NopeWebSave: function (path, text) {
    var loop = Browser.mainLoop || {};
    window.nopeHost.save(UTF8ToString(path), UTF8ToString(text),
                         { timingMode: loop.timingMode, timingValue: loop.timingValue });
  },

  // EM_TIMING_SETIMMEDIATE (2): the next frame runs as soon as the event loop lets it, not at the display's rate.
  // Called from a frame: before Unity starts the main loop, its start would set the display's rate again.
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
