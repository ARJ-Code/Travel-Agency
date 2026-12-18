#!/usr/bin/env python3
"""Generates TravelAgency.DataBase/Catalogs/countries.json from Unicode CLDR.

The countries are the ISO 3166-1 codes with a numeric code, without the user-assigned ones (AA, QM-QZ,
XA-XZ, ZZ) and the groupings (EU, EZ, UN). Each one has its English and Spanish name and the current
currency (ISO 4217) of CLDR.

CLDR data: Unicode License v3 (https://www.unicode.org/license.txt).

Usage: scripts/generate-countries.py [cldr-version]   (downloads from cdn.jsdelivr.net, default 46.0.0)
A schema change of the catalog needs a new migration (make migrate name=...).
"""
import json
import pathlib
import sys
import urllib.request

VERSION = sys.argv[1] if len(sys.argv) > 1 else "46.0.0"
OUT = pathlib.Path(__file__).resolve().parent.parent / "TravelAgency.DataBase" / "Catalogs" / "countries.json"
EXCLUDED = {"AA", "ZZ", "EU", "EZ", "UN"}


def cldr(package, path):
    url = f"https://cdn.jsdelivr.net/npm/{package}@{VERSION}/{path}"
    with urllib.request.urlopen(url, timeout=90) as response:
        return json.load(response)


def names(locale):
    data = cldr("cldr-localenames-full", f"main/{locale}/territories.json")
    return data["main"][locale]["localeDisplayNames"]["territories"]


def current_currency(history):
    for entry in history:
        for code, info in entry.items():
            if "_to" not in info and info.get("_tender") != "false":
                return code
    return None


def main():
    english, spanish = names("en"), names("es")
    codes = cldr("cldr-core", "supplemental/codeMappings.json")["supplemental"]["codeMappings"]
    currencies = cldr("cldr-core", "supplemental/currencyData.json")["supplemental"]["currencyData"]["region"]

    countries = []
    for code, mapping in sorted(codes.items()):
        user_assigned = code[0] == "X" or ("QM" <= code <= "QZ")
        # codes without a name are withdrawn (AN, CS...)
        if len(code) != 2 or "_numeric" not in mapping or code in EXCLUDED or user_assigned or code not in english:
            continue
        countries.append({
            "code": code,
            "code3": mapping["_alpha3"],
            "nameEn": english[code],
            "nameEs": spanish[code],
            "currency": current_currency(currencies.get(code, [])),
        })

    OUT.parent.mkdir(parents=True, exist_ok=True)
    OUT.write_text(json.dumps(countries, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(f"{len(countries)} countries written to {OUT}")


if __name__ == "__main__":
    main()
