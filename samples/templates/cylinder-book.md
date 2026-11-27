[MDHEADER]
{FILENAME("meas_", {GROUPVALUE("POL1")}, ".xlsx")}
{GROUPBY("POL1")}
{GROUPSHEET("FREQ")}
[/MDHEADER]
Вид измерения:{FIELD("MeasurementType", 1)}
Система координат:{FIELD("CoordinateSystem", 1)}
Антенна:{FIELD("AuxType", 1)}{FIELD("AuxIdentifier", 1)}
Начало измерения:{FIELD("DateStart", 1)}
Поляризация:{GROUPVALUE("POL1")}
Частота:{GROUPVALUE("FREQ")}

{TABLE("POS", "DATA", "AMP", "0.000", ";")}
