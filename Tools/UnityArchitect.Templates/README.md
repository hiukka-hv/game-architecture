# Template tools

Python 3 and Git 2.38 or newer. Branch rules are in [Templates and branches](../../Documentation/Templates.md).

## Start a template

```sh
git switch -c template/puzzle main
python -B Tools/UnityArchitect.Templates/new_template_feature.py Puzzle          # shows the files
python -B Tools/UnityArchitect.Templates/new_template_feature.py Puzzle --apply
```

It writes `Assets/Game/Puzzle/Gameplay` (and `Assets/Game/Puzzle/Tests`) with a runtime assembly, an empty installer on its prefab, the feature set
that points at the prefab, and a test assembly. Open Unity, then add scenes, routes, text and input maps to the
feature set. Create the template's Addressables group in Unity.

## Check the templates

```sh
python -B Tools/UnityArchitect.Templates/check_templates.py
```

For every `template/*` branch it reports files of `main` that the template changed or deleted (the Addressables
settings file is allowed), files it added outside its own folder (`Assets/Game/<Template>`, that is any folder
there but `Shell`, new Addressables groups and its landing page `.github/README.md`) and paths that would conflict when `main` is merged into it. It reads committed history
only and checks nothing out. It does not compile C# or run Unity tests; run those on the template after merging.
