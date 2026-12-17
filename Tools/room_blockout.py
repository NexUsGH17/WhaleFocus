"""Blockout of the reference room, so we can compare the 3D layout against the
GPT-generated concept image before any asset work.

Run:
    blender --background --python Tools/room_blockout.py -- <out.png>

Coordinate system: X right, Y into the room (back wall at +Y), Z up.
All sizes in metres. Tweak the numbers at the top of build_room() and re-run.
"""
import math
import sys

import bpy
from mathutils import Vector

OUT = sys.argv[-1] if sys.argv[-1].endswith(".png") else "//blockout.png"

# ---------------------------------------------------------------- geometry
ROOM = {"x": (-2.0, 2.0), "y": (0.0, 2.8), "z": (0.0, 2.6)}
WINDOW = {"x": (-0.10, 1.95), "z": (0.95, 2.35)}
DESK = {"x": (-1.95, 0.70), "y": (0.30, 1.00), "top": 0.74}
MONITOR = {"x": (-1.55, -0.95), "z": (0.98, 1.33), "y": 0.62}
SHELF = {"x": (-2.00, -1.72), "y": (1.55, 2.70), "z": (1.30, 2.20)}
CHAIR = {"x": (-0.15, 0.55), "y": (1.18, 1.80)}
LAMP = Vector((-1.75, 1.86, 1.58))

CAM_LOC = Vector((0.05, -1.55, 1.36))
CAM_TARGET = Vector((0.05, 1.70, 1.06))
CAM_LENS = 52.0

WIDE_LOC = Vector((0.00, -2.40, 1.75))
WIDE_TARGET = Vector((0.00, 1.60, 1.10))
WIDE_LENS = 28.0


def wipe():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def box(name, x0, x1, y0, y1, z0, z1, rgb):
    bpy.ops.mesh.primitive_cube_add(size=1.0,
                                    location=((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2))
    o = bpy.context.object
    o.name = name
    o.scale = (max(1e-4, x1 - x0), max(1e-4, y1 - y0), max(1e-4, z1 - z0))
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    o.color = (*rgb, 1.0)
    return o


def build_room():
    rx0, rx1 = ROOM["x"]
    ry0, ry1 = ROOM["y"]
    rz0, rz1 = ROOM["z"]
    wx0, wx1 = WINDOW["x"]
    wz0, wz1 = WINDOW["z"]

    box("floor", rx0, rx1, ry0, ry1, -0.02, 0.0, (0.30, 0.28, 0.26))
    box("ceiling", rx0, rx1, ry0, ry1, rz1, rz1 + 0.02, (0.20, 0.20, 0.22))
    box("wall_left", rx0 - 0.02, rx0, ry0, ry1, rz0, rz1, (0.34, 0.33, 0.36))
    box("wall_right", rx1, rx1 + 0.02, ry0, ry1, rz0, rz1, (0.34, 0.33, 0.36))

    # back wall built around the window opening
    box("wall_b_l", rx0, wx0, ry1, ry1 + 0.02, rz0, rz1, (0.34, 0.33, 0.36))
    box("wall_b_r", wx1, rx1, ry1, ry1 + 0.02, rz0, rz1, (0.34, 0.33, 0.36))
    box("wall_b_low", wx0, wx1, ry1, ry1 + 0.02, rz0, wz0, (0.34, 0.33, 0.36))
    box("wall_b_top", wx0, wx1, ry1, ry1 + 0.02, wz1, rz1, (0.34, 0.33, 0.36))

    # window glass, emissive stand-in for the city
    box("window", wx0, wx1, ry1 + 0.015, ry1 + 0.03, wz0, wz1, (0.55, 0.68, 0.95))
    # window mullion
    mid = (wx0 + wx1) / 2
    box("mullion", mid - 0.02, mid + 0.02, ry1 + 0.03, ry1 + 0.055, wz0, wz1, (0.15, 0.15, 0.17))

    # desk: top + two legs
    dx0, dx1 = DESK["x"]
    dy0, dy1 = DESK["y"]
    dt = DESK["top"]
    box("desk_top", dx0, dx1, dy0, dy1, dt - 0.04, dt, (0.46, 0.36, 0.30))
    box("desk_leg_l", dx0 + 0.03, dx0 + 0.08, dy0 + 0.03, dy1 - 0.03, 0.0, dt - 0.04, (0.34, 0.26, 0.22))
    box("desk_leg_r", dx1 - 0.08, dx1 - 0.03, dy0 + 0.03, dy1 - 0.03, 0.0, dt - 0.04, (0.34, 0.26, 0.22))

    # monitor
    mx0, mx1 = MONITOR["x"]
    mz0, mz1 = MONITOR["z"]
    box("monitor", mx0, mx1, MONITOR["y"] - 0.04, MONITOR["y"] - 0.02, mz0, mz1, (0.12, 0.12, 0.14))
    box("monitor_face", mx0 + 0.02, mx1 - 0.02, MONITOR["y"] - 0.055, MONITOR["y"] - 0.04,
        mz0 + 0.02, mz1 - 0.02, (0.62, 0.74, 0.95))
    box("monitor_stand", mx0 + 0.24, mx0 + 0.36, MONITOR["y"] - 0.10, MONITOR["y"] - 0.02,
        dt, mz0, (0.10, 0.10, 0.12))

    # shelf block on the left wall
    sx0, sx1 = SHELF["x"]
    sy0, sy1 = SHELF["y"]
    sz0, sz1 = SHELF["z"]
    box("shelf", sx0, sx1, sy0, sy1, sz0, sz1, (0.38, 0.30, 0.24))

    # chair: seat, back, post
    cx0, cx1 = CHAIR["x"]
    cy0, cy1 = CHAIR["y"]
    box("chair_seat", cx0, cx1, cy0, cy1, 0.42, 0.48, (0.16, 0.17, 0.22))
    box("chair_back", cx0 + 0.03, cx1 - 0.03, cy0 - 0.10, cy0 - 0.02, 0.48, 1.02, (0.16, 0.17, 0.22))
    box("chair_post", (cx0 + cx1) / 2 - 0.04, (cx0 + cx1) / 2 + 0.04,
        cy0 + 0.16, cy1 - 0.16, 0.02, 0.42, (0.12, 0.12, 0.14))

    # desk lamp arm
    box("lamp_arm", LAMP.x - 0.02, LAMP.x + 0.02, LAMP.y - 0.02, LAMP.y + 0.02,
        dt, LAMP.z, (0.14, 0.14, 0.15))
    box("lamp_head", LAMP.x - 0.13, LAMP.x + 0.13, LAMP.y - 0.10, LAMP.y + 0.10,
        LAMP.z - 0.04, LAMP.z + 0.05, (0.85, 0.72, 0.45))

    # character stand-in: a simple block so the frame reads
    box("char_body", -0.34, 0.34, 1.10, 1.48, 0.44, 1.24, (0.55, 0.62, 0.85))
    box("char_head", -0.16, 0.16, 1.12, 1.44, 1.24, 1.56, (0.78, 0.80, 0.88))


def build_camera(loc, target, lens):
    cam_data = bpy.data.cameras.new("Cam")
    cam_data.lens = lens
    cam_data.sensor_width = 36.0
    cam = bpy.data.objects.new("Cam", cam_data)
    bpy.context.collection.objects.link(cam)
    cam.location = loc
    direction = target - loc
    cam.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.camera = cam
    return cam


def setup_render():
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_WORKBENCH"
    sc.render.resolution_x = 1672
    sc.render.resolution_y = 940
    sc.render.resolution_percentage = 100
    sc.render.film_transparent = False
    sc.world = bpy.data.worlds.new("W")
    sc.world.color = (0.05, 0.05, 0.07)
    sh = sc.display.shading
    sh.light = "STUDIO"
    sh.color_type = "OBJECT"
    sh.show_shadows = True
    sh.show_cavity = True
    sh.cavity_type = "BOTH"
    sh.curvature_ridge_factor = 1.0
    sh.curvature_valley_factor = 1.0
    sc.display.render_aa = "8"
    sc.render.filepath = OUT


def main():
    wipe()
    build_room()
    bpy.context.view_layer.update()

    for tag, loc, tgt, lens in (("wide", WIDE_LOC, WIDE_TARGET, WIDE_LENS),
                                ("ref", CAM_LOC, CAM_TARGET, CAM_LENS)):
        for o in [o for o in bpy.data.objects if o.type == "CAMERA"]:
            bpy.data.objects.remove(o, do_unlink=True)
        build_camera(loc, tgt, lens)
        setup_render()
        bpy.context.scene.render.filepath = OUT.replace(".png", "_%s.png" % tag)
        bpy.ops.render.render(write_still=True)
        print("rendered ->", bpy.context.scene.render.filepath)


main()
