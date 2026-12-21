"""Verify the two managed Amafu payloads before NuGet publication."""
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ET
import zipfile

package, = sys.argv[1:]
with zipfile.ZipFile(package) as archive, tempfile.TemporaryDirectory() as folder:
    version = ET.fromstring(archive.read("Amafu.nuspec")).findtext("{*}metadata/{*}version")
    for tfm in ("net10.0", "net11.0"):
        prefix = f"tools/{tfm}/any/"
        settings = ET.fromstring(archive.read(prefix + "DotnetToolSettings.xml"))
        command = settings.find(".//Command")
        if command is None or command.get("Name") != "amafu" or command.get("EntryPoint") != "amafu.dll":
            raise SystemExit(f"Invalid Amafu entry point for {tfm}")
        config = json.loads(archive.read(prefix + "amafu.runtimeconfig.json"))
        if config["runtimeOptions"]["tfm"] != tfm:
            raise SystemExit(f"Incorrect runtime for {tfm}")
        for member in archive.namelist():
            if member.startswith(prefix):
                archive.extract(member, folder)
        output = subprocess.check_output(
            ["dotnet", str(Path(folder) / prefix / "amafu.dll"), "--version"], text=True
        ).strip()
        if output != f"amafu v{version}":
            raise SystemExit(f"Wrong tool version for {tfm}: {output}")
        print(tfm, output)
