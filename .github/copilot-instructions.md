# ProjectIcePlanet cloud development

This is a Unity 6000.5.8f1 C# game, not a JavaScript application. Preserve Unity
`.meta` files and asset GUIDs. Texture assets use Git LFS. Do not commit Library,
Temp, Logs, build output, licensing files, or credentials.

Read GAME_OPTIONS.txt and SCRAP_GENERATION.md before changing their systems.
Keep source code here; the browser build is delivered separately to
IamNomadic/IamNomadic.github.io under permafrost-web.

The WebGL Build and Website Test Actions workflow runs existing EditMode tests,
builds WebGL, and checks initialization in the website's real iframe. Missing
Unity licensing is a blocker, not a successful test. The setup-steps job only
fetches LFS assets and checks configuration; it does not install/activate Unity
or prove the game compiles. Keep licensing secrets in Actions, not the agent's
environment.

Open a source PR for review. Never bypass workflow approval, expose secrets to
fork PRs, push directly to the live website, or claim an unrun test passed.
Website publication is a manual main-branch run that opens a separate website
PR after tests pass; see REMOTE_WEBGL.md.

Browser filesystem access, StreamingAssets, fullscreen, cursor capture, audio,
and graphics settings need WebGL-specific consideration. Do not assume desktop
behavior works in a browser. Keep WebGL compression disabled and threads off
for the current GitHub Pages hosting configuration.

Supplied font redistribution rights are unresolved; preserve FONT_NOTICES.txt.
Do not enable the publication approval variable without the owner's confirmed
rights or replacement of restricted fonts.
