
import json
import sqlite3
from pathlib import Path

data_dir = Path(__file__).resolve().parent.parent / "MapData"

source = data_dir / "minnesota-roads.geojson"
database = data_dir / "minnesota-roads.db"

connection = sqlite3.connect(database)
cursor = connection.cursor()

cursor.executescript("""
DROP TABLE IF EXISTS road_index;
DROP TABLE IF EXISTS roads;

CREATE TABLE roads (
    id INTEGER PRIMARY KEY,
    highway TEXT,
    junction TEXT,
    oneway TEXT,
    name TEXT,
    geometry TEXT NOT NULL
);

CREATE VIRTUAL TABLE road_index USING rtree(
    id,
    min_latitude,
    max_latitude,
    min_longitude,
    max_longitude
);
""")

with source.open() as file:
    data = json.load(file)

counts = {
    "Freeway": 0,
    "Roundabouts": 0,
    "OneWays": 0
}

allowed_oneway_roads = {
    "residential",
    "primary",
    "secondary",
    "tertiary",
    "unclassified"
}

for feature in data["features"]:
    properties = feature["properties"]
    geometry = feature["geometry"]

    if geometry["type"] != "LineString":
        continue

    highway = properties.get("highway", "")
    junction = properties.get("junction", "")
    oneway = properties.get("oneway", "")
    name = properties.get("name", "")

    is_freeway = highway == "motorway"
    is_ramp = highway == "motorway_link"
    is_roundabout = junction == "roundabout"

    is_oneway = (
        oneway in ("yes", "-1")
        and highway in allowed_oneway_roads
        and not is_roundabout
    )

    if not any([
        is_freeway,
        is_ramp,
        is_roundabout,
        is_oneway
    ]):
        continue

    coordinates = geometry["coordinates"]

    if len(coordinates) < 2:
        continue

    latitudes = [point[1] for point in coordinates]
    longitudes = [point[0] for point in coordinates]

    cursor.execute("""
        INSERT INTO roads (
            highway, junction, oneway, name, geometry
        )
        VALUES (?, ?, ?, ?, ?)
    """, (
        highway,
        junction,
        oneway,
        name,
        json.dumps(coordinates)
    ))

    road_id = cursor.lastrowid

    cursor.execute("""
        INSERT INTO road_index
        VALUES (?, ?, ?, ?, ?)
    """, (
        road_id,
        min(latitudes),
        max(latitudes),
        min(longitudes),
        max(longitudes)
    ))

    if is_freeway:
        counts["Freeway"] += 1

    if is_roundabout:
        counts["Roundabouts"] += 1

    if is_oneway:
        counts["OneWays"] += 1

connection.commit()
connection.close()

print("Database created successfully!")

for skill, count in counts.items():
    print(f"{skill}: {count:,}")

print(f"Database: {database}")
print(f"Size: {database.stat().st_size / 1024**2:.2f} MB")
