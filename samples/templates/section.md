[MDHEADER]
{FILENAME("meas_", {GROUPVALUE("BEAM")}, "_", {GROUPVALUE("POL1")}, ".csv")}
{GROUPBY("BEAM", "POL1")}
{ENCODING("UTF-8-BOM")}
[/MDHEADER]
Вид измерения: {FIELD("MeasurementType")}
Система координат: {FIELD("CoordinateSystem")}
Тип камеры: {FIELD("ChamberType")}
Антенна: {FIELD("AuxType")}; {FIELD("AuxIdentifier")}
Начало измерения: {FIELD("DateStart")}
Луч: {GROUPVALUE("BEAM")}
Поляризация: {GROUPVALUE("POL1")}
Ширина полосы ПЧ: {FORMAT("0.0 Гц", {FIELD("IFBW")})}
Мощность: {FORMAT("0.00 дБм", {FIELD("P")})}

{TABLE("FREQ", "DATA", "AMP", "0.000", ";")}
