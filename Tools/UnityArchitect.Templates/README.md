# Template tools

Python 3 and Git 2.38 or newer. Branch rules are in [Templates and branches](../../Documentation/Templates.md).

## Start a template

```sh
git switch -c template/<name> main
python -B Tools/UnityArchitect.Templates/new_template_feature.py <Name>          # shows the files
python -B Tools/UnityArchitect.Templates/new_template_feature.py <Name> --apply
```

It writes `Assets/Game/<Name>/Gameplay` (and `Assets/Game/<Name>/Tests`) with a runtime assembly, an empty
installer on its prefab, the feature set that points at the prefab, and a test assembly. Open Unity, then add scenes,
routes, text and input maps to the feature set. Create the template's Addressables group in Unity.

## Check the templates

```sh
python -B Tools/UnityArchitect.Templates/check_templates.py
```

For every `template/*` branch it reports files of `main` that the template changed or deleted, files it added outside
its own places, and paths that would conflict when `main` is merged into it. What J2 and J5 allow passes: the
Addressables settings file, the validation baselines, any folder of `Assets/Game` but `Shell`, new Addressables groups,
the landing page `.github/README.md`, and the packaging files named after the template's folder
(`bundles/<name>.json`, `packages/<name>.json`, `templates/<name>-bundle-README.md`). It reads committed history
only and checks nothing out. It does not compile C# or run Unity tests; run those on the template after merging.
