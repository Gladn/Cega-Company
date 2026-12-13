"""Offline UnityPy checks; run with the JSON metadata exported from pinned DLLs.

python ContentAssets.Tests.py <BepInEx> <voice-names.json> <shotgun-fields.json>
This tool never loads Unity or edits bundles.
"""
import json
from pathlib import Path
import sys
import UnityPy

bep = Path(sys.argv[1])
expected_voices = set(json.loads(Path(sys.argv[2]).read_text(encoding="utf-8-sig")))
expected_fields = set(json.loads(Path(sys.argv[3]).read_text(encoding="utf-8-sig")))
content = bep / "plugins/Y4NGZ313-Y4NGZContent"
assert sorted(p.name for p in content.iterdir()) == ["y4ngz-stranger-voice.bundle"], "Unexpected Y4NGZ content installed"
env = UnityPy.load(str(content / "y4ngz-stranger-voice.bundle"))
audio_names = {obj.read().m_Name for obj in env.objects if obj.type.name == "AudioClip"}
assert expected_voices and not expected_voices - audio_names, f"Missing voices: {expected_voices-audio_names}"
print(f"PASS: all {len(expected_voices)} expected Stranger voice names exist; voice-only content installation.")

generic = bep / "plugins/Generic_GMD-Generic_Interiors"
paths = list(generic.glob("*single shotgun*.lethalbundle")) + list(generic.glob("*doohickey*.lethalbundle"))
assert len(paths) == 2
for path in paths:
    env = UnityPy.load(str(path))
    found = 0
    for obj in env.objects:
        if obj.type.name != "MonoBehaviour":
            continue
        data = obj.read()
        script = data.m_Script.deref().read()
        if script.m_ClassName != "CustomShotgun":
            continue
        assert script.m_Namespace == "" and script.m_AssemblyName.removesuffix(".dll") == "LethalGravityControl"
        fields = set(obj.read_typetree())
        assert not expected_fields - fields, f"Shotgun field mismatch: {expected_fields-fields}"
        found += 1
    assert found == 1, f"Unexpected shotgun components in {path.name}"
print("PASS: both original shotgun assets reference the restored author class and provide all serialized public fields.")
