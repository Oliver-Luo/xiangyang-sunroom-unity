using System;
using UnityEngine;

namespace XiangYang.Sim
{
    /// <summary>
    /// Exact pure-C# astronomical solar position solver (NOAA / Spencer double-precision formulation)
    /// for China Standard Time (UTC+8, reference meridian 120.0 deg E).
    /// Zero allocations, zero network access, zero map dependencies.
    /// </summary>
    public static class SolarAstronomy
    {
        private const double Deg2Rad = Math.PI / 180.0;
        private const double Rad2Deg = 180.0 / Math.PI;
        private const double CstStandardMeridianDeg = 120.0; // UTC+8 Beijing Time

        private static readonly int[] DaysPerMonth = { 31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31 };

        private static readonly string[] CompassLabelsCn =
        {
            "正北", "东北", "正东", "东南", "正南", "西南", "正西", "西北"
        };

        /// <summary>
        /// Computes exact solar altitude (deg), compass azimuth (0=N, 90=E, 180=S, 270=W),
        /// solar declination (deg), Equation of Time (min), and True Solar Time (min).
        /// </summary>
        public static SolarPosition ComputeSolarPosition(double latDeg, double lonDeg, int dayOfYear, double beijingHour)
        {
            int d = dayOfYear;
            if (d < 1) d = 1;
            else if (d > 365) d = 365;

            // Fractional year in radians (NOAA convention: Jan 1 = day 1, hour 12 = noon)
            double gamma = (2.0 * Math.PI / 365.0) * ((d - 1) + (beijingHour - 12.0) / 24.0);
            double cosG = Math.Cos(gamma);
            double sinG = Math.Sin(gamma);
            double cos2G = Math.Cos(2.0 * gamma);
            double sin2G = Math.Sin(2.0 * gamma);
            double cos3G = Math.Cos(3.0 * gamma);
            double sin3G = Math.Sin(3.0 * gamma);

            // Equation of Time in minutes (Spencer 1971 / NOAA)
            double eotMin = 229.18 * (
                0.000075
                + 0.001868 * cosG
                - 0.032077 * sinG
                - 0.014615 * cos2G
                - 0.040849 * sin2G);

            // Solar declination in radians (Spencer 1971 / NOAA)
            double declRad =
                0.006918
                - 0.399912 * cosG
                + 0.070257 * sinG
                - 0.006758 * cos2G
                + 0.000907 * sin2G
                - 0.002697 * cos3G
                + 0.001480 * sin3G;

            // True Solar Time (minutes) for China Standard Time (UTC+8, meridian 120 deg E)
            double timeOffsetMin = eotMin + 4.0 * (lonDeg - CstStandardMeridianDeg);
            double tstMin = beijingHour * 60.0 + timeOffsetMin;

            // Normalize TST into [0, 1440) for clean hour angle computation
            double wrappedTst = tstMin % 1440.0;
            if (wrappedTst < 0.0) wrappedTst += 1440.0;

            double haDeg = wrappedTst * 0.25 - 180.0;
            double haRad = haDeg * Deg2Rad;
            double latRad = latDeg * Deg2Rad;

            double sinLat = Math.Sin(latRad);
            double cosLat = Math.Cos(latRad);
            double sinDecl = Math.Sin(declRad);
            double cosDecl = Math.Cos(declRad);
            double cosHA = Math.Cos(haRad);
            double sinHA = Math.Sin(haRad);

            // Altitude angle alpha
            double sinAlt = sinLat * sinDecl + cosLat * cosDecl * cosHA;
            if (sinAlt > 1.0) sinAlt = 1.0;
            else if (sinAlt < -1.0) sinAlt = -1.0;
            double altRad = Math.Asin(sinAlt);

            // Singularity-free vector azimuth (North = 0, East = 90, South = 180, West = 270)
            double northComp = cosLat * sinDecl - sinLat * cosDecl * cosHA;
            double eastComp = -cosDecl * sinHA;
            double azRad = Math.Atan2(eastComp, northComp);
            double azDeg = (azRad * Rad2Deg + 360.0) % 360.0;

            double altDeg = altRad * Rad2Deg;

            return new SolarPosition
            {
                altitudeDeg = altDeg,
                azimuthDeg = azDeg,
                declinationDeg = declRad * Rad2Deg,
                equationOfTimeMin = eotMin,
                trueSolarTimeMin = wrappedTst,
                hourAngleDeg = haDeg,
                isAboveHorizon = altDeg > 0.0
            };
        }

        /// <summary>
        /// Computes exact local solar noon in Beijing Time (UTC+8) and peak solar altitude for a city & day.
        /// Uses 3 fixed-point iterations on Equation of Time -> accurate to < 0.001 min with 0 B GC.
        /// </summary>
        public static void ComputeSolarNoon(
            double latDeg,
            double lonDeg,
            int dayOfYear,
            out double noonBeijingHour,
            out double noonAltitudeDeg)
        {
            double h = 12.0 - (lonDeg - CstStandardMeridianDeg) * 4.0 / 60.0;
            for (int iter = 0; iter < 3; ++iter)
            {
                SolarPosition p = ComputeSolarPosition(latDeg, lonDeg, dayOfYear, h);
                h = 12.0 - (p.equationOfTimeMin + 4.0 * (lonDeg - CstStandardMeridianDeg)) / 60.0;
            }

            SolarPosition noonPos = ComputeSolarPosition(latDeg, lonDeg, dayOfYear, h);
            noonBeijingHour = h;
            noonAltitudeDeg = noonPos.altitudeDeg;
        }

        /// <summary>
        /// Solves the Beijing Time (UTC+8) hour on targetDayOfYear that preserves an exact True Solar Time (minutes).
        /// Uses 3 fixed-point iterations on Equation of Time -> accurate to < 0.001 min with 0 B GC.
        /// </summary>
        public static double ComputeBeijingHourForTrueSolarTime(
            double latDeg,
            double lonDeg,
            int targetDayOfYear,
            double targetTrueSolarTimeMin)
        {
            double lonOffsetHours = 4.0 * (lonDeg - CstStandardMeridianDeg) / 60.0;
            double targetTstHours = targetTrueSolarTimeMin / 60.0;
            double h = targetTstHours - lonOffsetHours;
            for (int iter = 0; iter < 3; ++iter)
            {
                SolarPosition p = ComputeSolarPosition(latDeg, lonDeg, targetDayOfYear, h);
                h = targetTstHours - (p.equationOfTimeMin / 60.0 + lonOffsetHours);
            }
            return h;
        }

        /// <summary>
        /// Maps world compass solar position into RoomRoot local unit vector pointing TOWARD the sun.
        /// RoomRoot convention: +Z = outward window normal, +Y = up, +X = 90 deg clockwise right when facing out the window.
        /// Example: South window (180 deg) -> +Z = South (180), +X = West (270), -X = East (90).
        /// </summary>
        public static Vector3 ComputeRoomToSunDirection(in SolarPosition solar, float windowOrientationDeg)
        {
            double altRad = solar.altitudeDeg * Deg2Rad;
            double relAzRad = (solar.azimuthDeg - windowOrientationDeg) * Deg2Rad;
            double cosAlt = Math.Cos(altRad);

            float x = (float)(cosAlt * Math.Sin(relAzRad));
            float y = (float)Math.Sin(altRad);
            float z = (float)(cosAlt * Math.Cos(relAzRad));

            Vector3 dir = new Vector3(x, y, z);
            float mag = dir.magnitude;
            return mag > 1e-6f ? dir / mag : Vector3.up;
        }

        /// <summary>
        /// Maps dayOfYear (1..365) to month (1..12) and day (1..31) in a standard non-leap calendar.
        /// Mar 20 = 79, Jun 21 = 172, Sep 22 = 265, Dec 21 = 355.
        /// </summary>
        public static void DayOfYearToMonthDay(int dayOfYear, out int month, out int day)
        {
            int rem = dayOfYear;
            if (rem < 1) rem = 1;
            else if (rem > 365) rem = 365;

            for (int m = 0; m < 12; ++m)
            {
                int dim = DaysPerMonth[m];
                if (rem <= dim)
                {
                    month = m + 1;
                    day = rem;
                    return;
                }
                rem -= dim;
            }

            month = 12;
            day = 31;
        }

        /// <summary>
        /// Returns solar term label if dayOfYear is within ±2 days of a solstice or equinox, otherwise empty string.
        /// </summary>
        public static string GetSolarTermLabelOrEmpty(int dayOfYear)
        {
            if (Math.Abs(dayOfYear - XiangYangConstants.DayWinterSolstice) <= 2) return "冬至";
            if (Math.Abs(dayOfYear - XiangYangConstants.DaySpringEquinox) <= 2) return "春分";
            if (Math.Abs(dayOfYear - XiangYangConstants.DaySummerSolstice) <= 2) return "夏至";
            if (Math.Abs(dayOfYear - XiangYangConstants.DayAutumnEquinox) <= 2) return "秋分";
            return string.Empty;
        }

        /// <summary>
        /// Returns 8-way Chinese compass direction string without allocation.
        /// </summary>
        public static string FormatCompassDirectionCn(double azimuthDeg)
        {
            double norm = ((azimuthDeg % 360.0) + 360.0) % 360.0;
            int idx = (int)Math.Floor((norm + 22.5) / 45.0) & 7;
            return CompassLabelsCn[idx];
        }
    }
}
