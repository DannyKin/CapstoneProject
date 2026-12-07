
import json
import sqlite3
from pathlib import Path

data_dir = Path(__file__).resolve().parent.parent / "MapData"

source = data_dir / "minnesota-expanded.geojson"
database = data_dir / "minnesota-expanded.db"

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
    maxspeed TEXT,
    surface TEXT,
    lanes TEXT,
    access TEXT,
    motor_vehicle TEXT,
    motorcar TEXT,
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

allowed_roads = {
    "motorway",
    "motorway_link",
    "trunk",
    "trunk_link",
    "primary",
    "primary_link",
    "secondary",
    "secondary_link",
    "tertiary",
    "tertiary_link",
    "residential",
    "unclassified"
}

counts = {}

for feature in data["features"]:
    properties = feature["properties"]
    geometry = feature["geometry"]

    if geometry["type"] != "LineString":
        continue

    highway = properties.get("highway", "")

    if highway not in allowed_roads:
        continue

    coordinates = geometry["coordinates"]

    if len(coordinates) < 2:
        continue

    latitudes = [point[1] for point in coordinates]
    longitudes = [point[0] for point in coordinates]

    cursor.execute("""
        INSERT INTO roads (
            highway, junction, oneway, name,
            maxspeed, surface, lanes,
            access, motor_vehicle, motorcar,
            geometry
        )
        VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
    """, (
        highway,
        properties.get("junction", ""),
        properties.get("oneway", ""),
        properties.get("name", ""),
        properties.get("maxspeed", ""),
        properties.get("surface", ""),
        properties.get("lanes", ""),
        properties.get("access", ""),
        properties.get("motor_vehicle", ""),
        properties.get("motorcar", ""),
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

    counts[highway] = counts.get(highway, 0) + 1

connection.commit()
connection.close()

print("Expanded database created successfully!")

for highway, count in sorted(counts.items()):
    print(f"{highway}: {count:,}")

print(f"Total roads: {sum(counts.values()):,}")
print(f"Database: {database}")
print(f"Size: {database.stat().st_size / 1024**2:.2f} MB")
