"""What a publish ships, read from its spruce.deps.json."""
import json


def shipped(deps_path):
    """(name, version) of every third-party library that brings a file into the AppImage."""
    deps = json.loads(open(deps_path, encoding="utf-8").read())
    target = deps["targets"][deps["runtimeTarget"]["name"]]
    result = []
    for key, files in target.items():
        if deps["libraries"][key]["type"] == "project" or not ("runtime" in files or "native" in files):
            continue
        name, version = key.split("/")
        result.append((name.removeprefix("runtimepack."), version))
    return result
