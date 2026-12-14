[MDHEADER]
{FILENAME("meas_", {GROUPVALUE("BEAM")}, ".xlsx")}
{GROUPBY("BEAM")}
{GROUPSHEET("FREQ")}
[/MDHEADER]
Вид измерения:{FIELD("MeasurementType", 1)}
Система координат:{FIELD("CoordinateSystem", 1)}
Антенна:{FIELD("AuxType", 1)}{FIELD("AuxIdentifier", 1)}
Начало измерения:{FIELD("DateStart", 1)}
Луч:{GROUPVALUE("BEAM", 1)}
Частота:{GROUPVALUE("FREQ", 1)}

{TABLE("POL1", "DATA", "AMP", "0.000", ";")}
