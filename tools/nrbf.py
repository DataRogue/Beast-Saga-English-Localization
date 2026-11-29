"""A small reader for .NET BinaryFormatter streams (MS-NRBF), enough for the game's ExcelData tables.

parse(bytes) returns the root object as plain Python: classes become dicts with a "$class" key,
arrays become lists, System.Collections.Generic.Dictionary and List become dict and list.
"""
import struct


class Ref:
    __slots__ = ("id",)

    def __init__(self, i):
        self.id = i


class Reader:
    def __init__(self, data):
        self.b = data
        self.i = 0
        self.objects = {}
        self.classes = {}   # metadata by object id
        self.libs = {}

    def u8(self):
        v = self.b[self.i]
        self.i += 1
        return v

    def fmt(self, f, n):
        v = struct.unpack_from(f, self.b, self.i)[0]
        self.i += n
        return v

    def i32(self):
        return self.fmt("<i", 4)

    def string(self):
        n = shift = 0
        while True:
            c = self.u8()
            n |= (c & 0x7F) << shift
            shift += 7
            if not c & 0x80:
                break
        s = self.b[self.i:self.i + n].decode("utf-8", "replace")
        self.i += n
        return s

    def primitive(self, t):
        if t == 1:
            return self.u8() != 0
        if t == 2:
            return self.u8()
        if t == 3:
            c = self.b[self.i]
            n = 1 if c < 0x80 else 2 if c < 0xE0 else 3 if c < 0xF0 else 4
            s = self.b[self.i:self.i + n].decode("utf-8", "replace")
            self.i += n
            return s
        if t == 5:
            return self.string()
        if t == 6:
            return self.fmt("<d", 8)
        if t == 7:
            return self.fmt("<h", 2)
        if t == 8:
            return self.fmt("<i", 4)
        if t == 9:
            return self.fmt("<q", 8)
        if t == 10:
            return self.fmt("<b", 1)
        if t == 11:
            return self.fmt("<f", 4)
        if t in (12, 13):
            return self.fmt("<q", 8)
        if t == 14:
            return self.fmt("<H", 2)
        if t == 15:
            return self.fmt("<I", 4)
        if t == 16:
            return self.fmt("<Q", 8)
        if t == 17:
            return None
        if t == 18:
            return self.string()
        raise ValueError(f"primitive type {t} at {self.i}")

    def class_info(self):
        oid = self.i32()
        name = self.string()
        n = self.i32()
        members = [self.string() for _ in range(n)]
        return oid, name, members

    def type_info(self, n):
        kinds = [self.u8() for _ in range(n)]
        extra = []
        for k in kinds:
            if k in (0, 7):
                extra.append(self.u8())
            elif k == 3:
                extra.append(self.string())
            elif k == 4:
                extra.append((self.string(), self.i32()))
            else:
                extra.append(None)
        return list(zip(kinds, extra))

    def members(self, meta):
        name, members, types = meta
        obj = {"$class": name}
        for idx, m in enumerate(members):
            if types and types[idx][0] == 0:
                obj[m] = self.primitive(types[idx][1])
            else:
                obj[m] = self.value()
        return obj

    def fill(self, n, kind=None, extra=None):
        out = []
        while len(out) < n:
            if kind == 0:
                out.append(self.primitive(extra))
                continue
            v = self.value()
            if isinstance(v, tuple) and v and v[0] == "$nulls":
                out.extend([None] * v[1])
            else:
                out.append(v)
        return out[:n]

    def value(self):
        """Read one record and return its value (a Ref for references)."""
        while True:
            t = self.u8()
            if t == 12:
                lid = self.i32()
                self.libs[lid] = self.string()
                continue
            break
        if t == 0:
            self.i += 16
            return self.value()
        if t == 1:
            oid = self.i32()
            meta = self.classes[self.i32()]
            obj = self.members(meta)
            self.objects[oid] = obj
            return obj
        if t in (2, 3, 4, 5):
            oid, name, members = self.class_info()
            types = self.type_info(len(members)) if t in (4, 5) else None
            if t in (3, 5):
                self.i32()
            meta = (name, members, types)
            self.classes[oid] = meta
            obj = {}
            self.objects[oid] = obj
            obj.update(self.members(meta))
            return obj
        if t == 6:
            oid = self.i32()
            s = self.string()
            self.objects[oid] = s
            return s
        if t == 7:
            oid = self.i32()
            atype = self.u8()
            rank = self.i32()
            lengths = [self.i32() for _ in range(rank)]
            if atype in (3, 4, 5):
                for _ in range(rank):
                    self.i32()
            kind = self.u8()
            extra = None
            if kind in (0, 7):
                extra = self.u8()
            elif kind == 3:
                extra = self.string()
            elif kind == 4:
                extra = (self.string(), self.i32())
            total = 1
            for n in lengths:
                total *= n
            arr = []
            self.objects[oid] = arr
            arr.extend(self.fill(total, kind, extra))
            return arr
        if t == 8:
            return self.primitive(self.u8())
        if t == 9:
            return Ref(self.i32())
        if t == 10:
            return None
        if t == 11:
            raise EOFError
        if t == 13:
            return ("$nulls", self.u8())
        if t == 14:
            return ("$nulls", self.i32())
        if t == 15:
            oid = self.i32()
            n = self.i32()
            pt = self.u8()
            arr = [self.primitive(pt) for _ in range(n)]
            self.objects[oid] = arr
            return arr
        if t in (16, 17):
            oid = self.i32()
            n = self.i32()
            arr = []
            self.objects[oid] = arr
            arr.extend(self.fill(n))
            return arr
        raise ValueError(f"record type {t} at {self.i - 1}")


def _resolve(v, objects, seen):
    if isinstance(v, Ref):
        return _resolve(objects.get(v.id), objects, seen)
    if isinstance(v, (dict, list)):
        if id(v) in seen:
            return seen[id(v)]
    if isinstance(v, list):
        out = []
        seen[id(v)] = out
        out.extend(_resolve(x, objects, seen) for x in v)
        return out
    if isinstance(v, dict):
        cls = v.get("$class", "")
        if cls.startswith("System.Collections.Generic.Dictionary"):
            out = {}
            seen[id(v)] = out
            pairs = _resolve(v.get("KeyValuePairs"), objects, seen) or []
            for p in pairs:
                out[p.get("key")] = p.get("value")
            return out
        if cls.startswith("System.Collections.Generic.List"):
            items = _resolve(v.get("_items"), objects, seen) or []
            out = items[:v.get("_size", len(items))]
            seen[id(v)] = out
            return out
        out = {}
        seen[id(v)] = out
        for k, x in v.items():
            out[k] = x if k == "$class" else _resolve(x, objects, seen)
        return out
    return v


def parse(data):
    r = Reader(data)
    root = r.value()
    try:
        while True:
            r.value()   # trailing records (referenced objects) until MessageEnd
    except (EOFError, IndexError):
        pass
    return _resolve(root, r.objects, {})
