# Remote changes, WebGL builds, and website updates

## What runs without your PC

The intended loop is:

1. Start a Copilot cloud session scoped to IamNomadic/ProjectIcePlanet on GitHub
   or GitHub Mobile. Describe a change and ask for a source pull request.
2. Review the PR and approve its GitHub Actions run if GitHub requires approval
   for agent-authored workflows. The agent cannot approve its own run.
3. `WebGL Build and Website Test` runs the existing Unity EditMode tests,
   builds WebGL, and launches Chromium against the existing website checkout
   with the new game placed in its iframe. Reports and the build are downloadable
   from the Actions run. This is not a hosted preview URL.
4. Merge the source PR to main. A main push also runs build/test.
5. From GitHub Actions, run `WebGL Build and Website Test` on **main** with
   **publish_website** checked. It builds and tests that revision again, then
   opens a PR in IamNomadic/IamNomadic.github.io replacing only `permafrost-web`.
6. Review the report and website PR. Merge the website PR to publish through
   the site's existing main-branch GitHub Pages deployment.

GitHub Mobile can start and track cloud sessions. If it does not expose a
workflow's Run workflow/input controls, use GitHub in your phone's browser.
Your PC can remain off: all jobs use GitHub-hosted Ubuntu runners.
Copilot plan availability, agent access, Actions usage, and Unity licensing
still apply. Builds can consume significant runner time, disk and cache space.

## One-time repository configuration

### Unity build licensing

In **ProjectIcePlanet > Settings > Secrets and variables > Actions**, configure:

| Secret | Purpose |
| --- | --- |
| `UNITY_EMAIL` | Unity build account |
| `UNITY_PASSWORD` | Unity build account password |
| `UNITY_LICENSE` | Supported Personal license file contents, if applicable |
| `UNITY_SERIAL` | Pro serial instead of UNITY_LICENSE, if applicable |

Use the activation route appropriate to your Unity plan and organization.
GameCI's current instructions require email/password plus a license or serial.
Do not paste secrets into issues, PRs, agent prompts, source code, or this file.
A supported license server or Unity Build Automation is an alternative if
your license cannot be activated reliably on ephemeral Actions runners; that
requires adapting the workflow, not skipping activation.

No license secrets were configured when this pipeline was introduced, so its
first Unity job is expected to stop with an explicit prerequisite error.
After configuration, rerun the workflow. A successful configuration check or
available container image is not evidence of a successful Unity build.

The pinned image is `unityci/editor:ubuntu-6000.5.8f1-webgl-3`; its availability
was checked against Docker Hub. Update both Unity steps, the artifact helper
version check, and project version together when upgrading Unity.
The first real cloud run must still establish that all packages, including
Microsoft GDK, import and compile on Linux. Do not remove platform packages
merely to conceal a failing build.

### Website publication

In **ProjectIcePlanet > Settings > Environments**, configure
`website-publishing`:

- Add a required human reviewer where your GitHub plan supports it.
- Restrict deployment branches to main.
- Add secret `SITE_PUBLISH_TOKEN`: a fine-grained GitHub PAT restricted to
  **IamNomadic.github.io**, with **Contents: read/write** and
  **Pull requests: read/write**. Use an expiry and rotate it.
- After resolving every bundled font's embedding/redistribution rights, set
  environment variable `FONT_REDISTRIBUTION_APPROVED` to exactly `true`.
  Existing demo/personal-use fonts do not establish permission to distribute.

The default source repository GITHUB_TOKEN cannot write to another repository.
A narrowly scoped GitHub App installation token can replace the PAT with a
workflow change. The publication credential is supplied only to the publishing
action, never to the cloud agent or Unity build.

Publication opens a PR, not a live deployment. The website currently publishes
main's root through GitHub Pages at https://www.thedesert.ca/. A PAT-authored
website PR/merge uses the existing Pages deployment route; no change to website
hosting or global Pages settings is required.

Source publishing runs must be on main, and an outdated source SHA is rejected.
Existing website files outside permafrost-web are preserved. Debug-only build
folders are excluded. The final website merge remains your publishing decision.

## What the browser check proves

The check loads `play-permafrost.html`, finds its existing game iframe, downloads
the new game, waits for Unity's initialization promise, and checks for browser
errors and failed game resources. It saves a screenshot and failure traces.
The loader is instrumented only in the test browser, not in the shipped build.

It does **not** prove complete gameplay correctness, GPU performance, mobile
controls, all browsers, or successful live hosting. Manually check:

- Title, IceField and Chase; movement, grapple, collisions and generated scrap.
- Escape/pause, pointer lock, fullscreen and keyboard rebinding in a browser.
- Audio after a user gesture; settings and crosshair persistence after reload.
- Crosshair preset discovery/loading: current StreamingAssets filesystem reads
  need a WebGL web-request approach for bundled presets.
- Browser refresh/cache updates and acceptable download/render performance.

The automatic browser uses Chromium software rendering. This is a startup and
website-integration smoke check, not a frame-rate benchmark.
During pipeline setup, the previous website build initialized but failed this
check with missing `SphereCollider` component errors and a TitlePlanet material
missing `_MainTex`. Those are baseline errors in the existing published build,
not a build/test result for the latest source. They were not suppressed.
For a shareable preview before merging, add separate preview hosting/deployment
as a later step; this workflow only provides artifacts and reports before live
publication.

## Hosting and size constraints

The current project uses uncompressed WebGL output and no WebGL threads. The
configuration check enforces those settings because GitHub Pages does not offer
arbitrary response-header configuration. To enable Unity compression, use and
verify decompression fallback or choose a host with the required headers, and
update validation accordingly. Threaded Web builds require additional hosting
and browser considerations.

The helper rejects missing WebGL output, shipping symlinks, individual files
at/above 100 MiB, and a game or assembled site at/above 1 GiB. GitHub Pages' total
site and bandwidth limits still apply. Generated `.wasm`/`.data` files are normal
website Git files, not LFS pointers. Repeated large build commits grow website
history; use a release/CDN delivery strategy if this becomes expensive.

The previous website build's data and WebAssembly files totaled about 136 MB.
Measure the new build rather than assuming it stays that size.

## References

- [Start Copilot cloud sessions](https://docs.github.com/en/copilot/how-tos/use-copilot-agents/cloud-agent/start-copilot-sessions)
- [Copilot on GitHub Mobile](https://docs.github.com/en/copilot/how-tos/use-copilot-agents/cloud-agent/use-cloud-agent-on-mobile)
- [GameCI Unity builder](https://game.ci/docs/github/builder/)
- [GameCI activation](https://game.ci/docs/github/activation/)
- [Unity Web deployment](https://docs.unity3d.com/6000.0/Documentation/Manual/webgl-deploying.html)
- [GitHub Pages limits](https://docs.github.com/en/pages/getting-started-with-github-pages/github-pages-limits)
