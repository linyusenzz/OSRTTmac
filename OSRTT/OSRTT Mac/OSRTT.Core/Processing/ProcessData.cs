using System;
using System.Collections.Generic;
using System.Linq;
using MathNet.Numerics.Interpolation;
using OSRTT.Core.Settings;

namespace OSRTT.Core.Processing
{
    public class ProcessData
    {
        // Processing constants
        private const int DefaultStartDelay = 150;
        private const int MaxStartDelay = 250;
        private const int TestLatencyThreshold = 8000;
        private const int TestLatencyStartCheck = 150;
        private const int TestLatencyEndCheck = 30;
        private const int TestLatencyMinCheck = 30;
        private const int TestLatencyMaxIndex = 400;
        
        // Noise level thresholds for moving average window size
        private const int NoiseLowThreshold = 250;
        private const int NoiseMediumThreshold = 500;
        private const int NoiseHighThreshold = 750;
        private const int MovingAverageLowNoise = 20;
        private const int MovingAverageMediumNoise = 30;
        private const int MovingAverageHighNoise = 40;
        private const int MovingAverageVeryHighNoise = 50;
        
        // Backlight flicker detection
        private const int FlickerLookBehind = 3;
        private const int FlickerLookAhead = 100;
        private const double FlickerDropThreshold = 0.5;
        private const double FlickerRecoveryThreshold = 0.9;
        private const int FlickerExtraSamples = 5;
        
        // Response time detection
        private const int TransitionVerifyForward = 50;
        private const int TransitionVerifyForwardLong = 100;
        private const int TransitionVerifyForwardVeryLong = 125;
        private const int TransitionVerifyForwardExtraLong = 150;
        private const int TransitionVerifyBackward = 100;
        private const int TransitionVerifyBackwardLong = 125;
        private const int TransitionVerifyBackwardVeryLong = 150;
        
        // Overshoot detection
        private const int OvershootThreshold = 100;
        private const int MaxRgbValue = 261;
        private const int SaturationRgbValue = 256;
        private const int SaturationLightLevel = 65500;
        private const int MaxLightLevel = 65520;
        
        // Outlier rejection
        private const double OutlierMedianFactor = 0.8;
        private const double OutlierIqrFactor = 1.5;
        
        // Gamma table
        private const int GammaTableSize = 307;
        private const int GammaRgbStep = 17;
        
        // Clipped graph detection
        private const int ClippedGraphThreshold = 64500;
        private const int DefaultSmoothPeriod = 10;
        
        // VRR Score weights
        private const double VrrFrameTimeWeight = 0.1;
        private const double VrrOvershootWeight = 0.1;
        private const double VrrPerceivedWeight = 0.3;
        private const double VrrInitialWeight = 0.5;
        private const double FrameTimeScoreMultiplier = 10;
        private const double FrameTimeScoreBase = 10;

        public static string LastProcessingError { get; private set; } = string.Empty;

        public class rtMethods
        {
            public string Type { get; set; }
            public string Name { get; set; }
            public int Tolerance { get; set; }
            public bool gammaCorrected { get; set; }
            public bool percentage { get; set; }
        }
        public class osMethods
        {
            public string Type { get; set; }
            public string Name { get; set; }
            public bool endPercent { get; set; }
            public bool rangePercent { get; set; }
            public bool gammaCorrected { get; set; }
        }
        public class resultSelection
        {
            public int arrayIndex { get; set; }
            public int resultIndex { get; set; }
            public rtMethods rtStyle { get; set; }
            public osMethods osStyle { get; set; }
        }
        public class graphResult
        {
            public double Time { get; set; }
            public int startIndex { get; set; }
            public int endIndex { get; set; }
            public double Overshoot { get; set; }
            public int offset { get; set; }
        }
        public class processedResult
        {
            public int StartingRGB { get; set; }
            public int EndRGB { get; set; }
            public double SampleTime { get; set; }
            public double initTime { get; set; }
            public int initStartIndex { get; set; }
            public int initEndIndex { get; set; }
            public double perTime { get; set; }
            public int perStartIndex { get; set; }
            public int perEndIndex { get; set; }
            public double compTime { get; set; }
            public int compStartIndex { get; set; }
            public int compEndIndex { get; set; }
            public double Overshoot { get; set; }
            public double overshootRGB { get; set; }
            public double visualResponseRating { get; set; }
            public double inputLag { get; set; }
            public int offset { get; set; }
        }
        public class rawResultData
        {
            public int StartingRGB { get; set; }
            public int EndRGB { get; set; }
            public int TimeTaken { get; set; }
            public int SampleCount { get; set; }
            public double SampleTime { get; set; }
            public List<int> Samples { get; set; }
            public int noiseLevel { get; set; }
        }
        public class gammaResult
        {
            public int RGB { get; set; }
            public int LightLevel { get; set; }
        }
        public class runSettings
        {
            public string RunName { get; set; }
            public string DateAndTime { get; set; }
            public string MonitorName { get; set; }
            public string EDIDProductcode { get; set; }
            public int RefreshRate { get; set; }
            public string Resolution { get; set; }
            public int FPSLimit { get; set; }
            public bool Vsync { get; set; }
            public string OverdriveMode { get; set; } = "";
            public int Mode { get; set; }
            public rtMethods rtMethod { get; set; }
            public osMethods osMethod { get; set; }
            public string ExtraInfo { get; set; }
            public int MovingAverageSize { get; set; }
            public bool AddedDelay { get; set; }
        }

        public class normalisedGamma
        {
            public double gammaTitle { get; set; }
            public List<double> normalisedData { get; set; }
        }

        public static List<normalisedGamma> NormalGamma = new List<normalisedGamma>
        {
            new normalisedGamma
            {
                gammaTitle = 1.6,
                normalisedData = new List<double> {0,0.013,0.040,0.076,0.121,0.172,0.231,0.295,0.366,0.442,0.523,0.609,0.700,0.795,0.895,1,1.109,1.222,1.339}
            },
            new normalisedGamma
            {
                gammaTitle = 1.8,
                normalisedData = new List<double> {0,0.008,0.027,0.055,0.093,0.138,0.192,0.254,0.323,0.399,0.482,0.572,0.669,0.773,0.883,1,1.123,1.253,1.388}
            },
            new normalisedGamma
            {
                gammaTitle = 2.0,
                normalisedData = new List<double> {0,0.004,0.018,0.040,0.071,0.111,0.160,0.218,0.284,0.360,0.444,0.538,0.640,0.751,0.871,1,1.138,1.284,1.440}
            },
            new normalisedGamma
            {
                gammaTitle = 2.2,
                normalisedData = new List<double> {0,0.003,0.012,0.029,0.055,0.089,0.133,0.187,0.251,0.325,0.410,0.505,0.612,0.730,0.859,1,1.153,1.317,1.493}
            },
            new normalisedGamma
            {
                gammaTitle = 2.4,
                normalisedData = new List<double> {0,0.002,0.008,0.021,0.042,0.072,0.111,0.161,0.221,0.293,0.378,0.475,0.585,0.709,0.847,1,1.168,1.350,1.549}
            },
            new normalisedGamma
            {
                gammaTitle = 2.6,
                normalisedData = new List<double> {0,0.001,0.005,0.015,0.032,0.057,0.092,0.138,0.195,0.265,0.348,0.446,0.560,0.689,0.836,1,1.183,1.385,1.606}
            }
        };
        public class VRRKey
        {
            public string Name { get; set; }
            public int Type { get; set; }
            public double Best { get; set; }
            public double Middle { get; set; }
            public double Worst { get; set; }
        }

        public List<VRRKey> VRRTable = new List<VRRKey>
        {
            new VRRKey { Name = "IRT", Type=0, Best=2, Middle=14, Worst=28 },
            new VRRKey { Name = "PRT", Type=1, Best=2, Middle=8, Worst=16 },
            new VRRKey { Name = "OS", Type=2, Best=5, Middle=15, Worst=25 }
        };

        public graphResult processGraphResult(List<List<rawResultData>> data, resultSelection res, int startDelay, List<gammaResult> processedGamma, string rtType, runSettings runSetting)
        {
            try
            {
                processedResult proc = ProcessResponseTimeData(data, res, startDelay, processedGamma, runSetting);
                graphResult gProc = new graphResult();
                if (rtType == "complete")
                {
                    gProc.Time = proc.compTime;
                    gProc.startIndex = proc.compStartIndex;
                    gProc.endIndex = proc.compEndIndex;
                }    
                else if (rtType == "perceived")
                {
                    gProc.Time = proc.perTime;
                    gProc.startIndex = proc.perStartIndex;
                    gProc.endIndex = proc.perEndIndex;
                }
                else if (rtType == "initial")
                {
                    gProc.Time = proc.initTime;
                    gProc.startIndex = proc.initStartIndex;
                    gProc.endIndex = proc.initEndIndex;
                }
                gProc.Overshoot = proc.Overshoot;
                gProc.offset = proc.offset;
                return gProc;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"processGraphResult error: {ex.Message}");
                return null;
            }
        }

        public List<gammaResult> processGammaTable(List<int[]> gamma, List<rawResultData> data)
        {
            if (gamma.Count != 0)
            {
                double[] rgbVals = new double[gamma.Count + 3];
                double[] lightLevelVals = new double[gamma.Count + 3];
                for (int i = 0; i < gamma.Count; i++)
                { 
                    int[] dataLine = gamma[i].Skip(300).ToArray();
                    int lineAverage = 0;
                    for (int j = 0; j < (dataLine.Length - 100); j++)
                    {
                        lineAverage += dataLine[j];
                    }
                    foreach (var result in data)
                    {
                        if (result.StartingRGB == gamma[i][0])
                        {
                            result.noiseLevel = (dataLine.Max() - dataLine.Min());
                        }
                    }
                    lineAverage /= (dataLine.Length - 100);
                    rgbVals[i] = gamma[i][0];
                    lightLevelVals[i] = lineAverage;
                }
                // Extrapolate upwards to catch overshoot above RGB 255. Extended gamma rows
                // already use 17-point spacing; standard gamma rows use 51-point spacing, so
                // the extrapolated RGB values must be based on the last measured point.
                double[] normalRGB = new double[rgbVals.Length];
                double[] normalLight = new double[lightLevelVals.Length];
                double peakLight = lightLevelVals[gamma.Count - 1];
                for (int i = 0; i < normalLight.Length - 3; i++)
                {
                    normalRGB[i] = rgbVals[i];
                    normalRGB[i] /= 255;
                    normalLight[i] = lightLevelVals[i];
                    normalLight[i] = normalLight[i] / peakLight;
                }
                List<double> closestMatchGamma = NormalGamma[0].normalisedData;
                double gammaDifference = 100;
                foreach (var g in NormalGamma)
                {
                    double diff = 0;
                    for (int a = 0; a < normalLight.Length; a++)
                    {
                        double big = normalLight[a];
                        double little = g.normalisedData[a];
                        if (big < little)
                        {
                            little = normalLight[a];
                            big = g.normalisedData[a];
                        }
                        diff += big - little;
                    }
                    if (diff < gammaDifference)
                    {
                        gammaDifference = diff;
                        closestMatchGamma = g.normalisedData;
                    }
                } 
                var useNormalGammaExtrapolation = gamma.Count >= 16;
                var lastMeasuredRgb = rgbVals[gamma.Count - 1];
                var lastMeasuredLight = lightLevelVals[gamma.Count - 1];
                var previousMeasuredRgb = gamma.Count > 1 ? rgbVals[gamma.Count - 2] : lastMeasuredRgb - GammaRgbStep;
                var previousMeasuredLight = gamma.Count > 1 ? lightLevelVals[gamma.Count - 2] : lastMeasuredLight;
                var measuredSlope = previousMeasuredRgb == lastMeasuredRgb
                    ? 0
                    : (lastMeasuredLight - previousMeasuredLight) / (lastMeasuredRgb - previousMeasuredRgb);

                for (int k = gamma.Count; k < normalLight.Length; k++)
                {
                    double rgb = lastMeasuredRgb + (GammaRgbStep * (k - gamma.Count + 1));
                    double val = useNormalGammaExtrapolation && k < closestMatchGamma.Count
                        ? closestMatchGamma[k] * peakLight
                        : lastMeasuredLight + (measuredSlope * (rgb - lastMeasuredRgb));

                    rgbVals[k] = rgb;
                    lightLevelVals[k] = Math.Round(Math.Max(lastMeasuredLight, val), 0);
                }
    

                IInterpolation spline = CubicSpline.InterpolatePchipSorted(rgbVals, lightLevelVals);
                List<gammaResult> xy = new List<gammaResult>();
                for (int k = 0; k < 307; k++)
                {
                    xy.Add(new gammaResult { RGB = k,  LightLevel = (int)Math.Round(spline.Interpolate(k)) });
                }
                return xy;
            }
            else
            {
                return null;
            }
        }

        public int processTestLatency(List<int> testLatency)
        {
            int startDelay = DefaultStartDelay;
            if (testLatency.Count != 0)
            {
                int[] tl = testLatency.Skip(5).ToArray();
                for (int n = 0; n < tl.Length; n++)
                {
                    if (tl[n] > TestLatencyThreshold)
                    {
                        if (n <= TestLatencyStartCheck && n > TestLatencyEndCheck)
                        {
                            startDelay = n - TestLatencyEndCheck;
                        }
                        else if (n < TestLatencyMinCheck)
                        {
                            n /= 2;
                            startDelay = n;
                        }
                        else if (n > TestLatencyMaxIndex)
                        {
                            startDelay = MaxStartDelay;
                        }
                        break;
                    }
                }
            }
            return startDelay;
        }

        public int[] smoothData(int[] samples, int period)
        {
            int[] buffer = new int[period];
            int[] averagedSamples = new int[samples.Length];
            int current_index = 0;
            for (int a = 0; a < samples.Length; a++)
            {
                buffer[current_index] = samples[a] / period;
                int movAvg = 0;
                for (int b = 0; b < period; b++)
                {
                    movAvg += buffer[b];
                }
                averagedSamples[a] = movAvg;
                current_index = (current_index + 1) % period;
            }
            return averagedSamples.Skip(period).ToArray();
        }

        public class CulledSamples
        {
            public int[] sampleArray { get; set; }
            public int NoiseLevel { get; set; } = 0;
        }

        public CulledSamples CullBacklightFlicker(int[] samplesIn)
        {
            int[] samples = new int[samplesIn.Length];
            Array.Copy(samplesIn, samples, samplesIn.Length);
            // Search for flicker drops
            List<int> flickerLocations = new List<int>();
            int lookBehind = 3;
            int lookAhead = 100;
            
            // Check for flicker at the START of samples
            if (samples.Length > lookAhead)
            {
                // Find the baseline from the first few stable samples after any initial flicker
                int baselineStart = Math.Min(lookAhead, samples.Length - 1);
                int baseline = samples[baselineStart];
                for (int i = baselineStart + 1; i < Math.Min(baselineStart + 50, samples.Length); i++)
                {
                    if (samples[i] > baseline) baseline = samples[i];
                }
                
                // Check if early samples show a dramatic drop compared to baseline
                for (int i = 0; i < Math.Min(lookAhead, samples.Length); i++)
                {
                    if (samples[i] < baseline * 0.5)
                    {
                        flickerLocations.Add(i);
                    }
                    else
                    {
                        break; // Found stable region, stop checking
                    }
                }
            }
            
            for (int i = lookBehind; i < samples.Length; i++)
            {
                // check if current sample has dropped dramatically
                if (samples[i] < (samples[i-lookBehind] * 0.5))
                {
                    List<int> potentialLocations = new List<int>();
                    potentialLocations.AddRange(new List<int> { i - 2, i - 1, i });
                    for (int k = i + 1; k < i + lookAhead; k++)
                    {
                        if (k >= samples.Length) { break; }
                        if (samples[k] < samples[i] || samples[k] < (samples[i] * 1.1) || samples[k] < (samples[i - lookBehind] * 0.5))
                        {
                            potentialLocations.Add(k);
                        }
                        else if (samples[k] > (samples[i-lookBehind] * 0.9))
                        {
                            // samples DO go back up, stop searching, add drops to list, skip ahead
                            flickerLocations.AddRange(potentialLocations);
                            // add another 5 samples to be removed to ensure endpoint accuracy
                            int lastLocation = potentialLocations.Last();
                            flickerLocations.AddRange(new List<int> { lastLocation + 1, lastLocation + 2, lastLocation + 3, lastLocation + 4, lastLocation + 5 });
                            i = k + 5;
                            break;
                        }
                    }
                }
            }

            if (flickerLocations.Count != 0 && ProcessingContext.Options.FlickerCulling)
            {
                if (flickerLocations.Last() >= samples.Length - 1)
                {
                    for (int m = flickerLocations.Count - 1; m > 0; m-- )
                    {
                        if (flickerLocations[m] >= samples.Length - 1)
                        {
                            flickerLocations.RemoveAt(m);
                        }
                        else { break; }
                    }
                }
                for (int p = 0; p < flickerLocations.Count; p++)
                {
                    // Find current continuous group to replace
                    int startLocation = flickerLocations[p];
                    int endLocation = flickerLocations[p];
                    for (int m = p + 1; m < flickerLocations.Count; m++)
                    {
                        if ((flickerLocations[m] - 1) == endLocation)
                        {
                            endLocation = flickerLocations[m];
                        }
                        else
                        {
                            p = m;
                            break;
                        }
                    }

                    if (startLocation <= 0 || endLocation >= samples.Length - 1)
                    {
                        continue;
                    }

                    // Replace the group
                    // Optional upgrade - include more results then only take the middle ones
                    double[] rawX = new double[2];
                    double[] rawY = new double[2];
                    rawX[0] = 0;
                    rawX[1] = 1;
                    rawY[0] = samples[startLocation - 1];
                    rawY[1] = samples[endLocation + 1];
                    int replacementLength = endLocation - startLocation + 2;
                    for (int q = 0; q < replacementLength; q++)
                    {
                        double ratio = replacementLength == 1 ? 0 : (double)q / (replacementLength - 1);
                        samples[startLocation - 1 + q] = (int)Math.Round(rawY[0] + ((rawY[1] - rawY[0]) * ratio));
                    }
                }
                int max = 0;
                int min = 65536;
                for (int i = 20; i < 300; i++)
                {
                    if (samples[i] < min) { min = samples[i]; }
                    else if (samples[i] > max) { max = samples[i]; }
                }

                return new CulledSamples { sampleArray = samples, NoiseLevel = max - min };
            }
            else { return new CulledSamples { sampleArray = samples, NoiseLevel = 0 }; }
        }
        
        /// <summary>
        /// Process raw response time data finding 
        /// </summary>
        /// <param name="data">list of list of raw result data</param>
        /// <param name="res">which result to process this time</param>
        /// <param name="startDelay">how many samples to use at the start to get a good starting level</param>
        /// <param name="processedGamma">the gamma table</param>
        /// <param name="runSetting">the settings used to process the data</param>
        /// <returns></returns>
        public processedResult ProcessResponseTimeData(List<List<rawResultData>> data, resultSelection res, int startDelay, List<gammaResult> processedGamma, runSettings runSetting)
        {
            //This is a long one. This is the code that builds the gamma curve, finds the start/end points and calculates response times and overshoot % (gamma corrected)
            List<double[]> processedData = new List<double[]>();

            // First, create gamma array from the data
            List<int[]> localGamma = new List<int[]>();
            List<int[]> fullGammaTable = new List<int[]>();
            List<int[]> smoothedDataTable = new List<int[]>();
            
            try //Wrapped whole thing in try just in case
            {
                // Save start, end, time and sample count then clear the values from the array
                int StartingRGB = data[res.arrayIndex][res.resultIndex].StartingRGB;
                int EndRGB = data[res.arrayIndex][res.resultIndex].EndRGB;
                int TimeTaken = data[res.arrayIndex][res.resultIndex].TimeTaken;
                int SampleCount = data[res.arrayIndex][res.resultIndex].SampleCount;
                int[] samples = data[res.arrayIndex][res.resultIndex].Samples.ToArray();

                double SampleTime = ((double)TimeTaken / (double)SampleCount); // Get the time taken between samples

                int[] originalSamples = new int[samples.Length];
                Array.Copy(samples, originalSamples, samples.Length); // make a copy just in case...
                // Clean up flicker noise before filtering regular noise
                CulledSamples culledSamples = CullBacklightFlicker(samples);
                Array.Copy(culledSamples.sampleArray, samples, culledSamples.sampleArray.Length);

                // Clean up noisy data using moving average function
                int period = 10;
                int noise = data[res.arrayIndex][res.resultIndex].noiseLevel;
                if (culledSamples.NoiseLevel != 0)
                {
                    noise = culledSamples.NoiseLevel;
                }
                if (noise < NoiseLowThreshold)
                {
                    period = MovingAverageLowNoise;
                }
                else if (noise < NoiseMediumThreshold)
                {
                    period = MovingAverageMediumNoise;
                }
                else if (noise < NoiseHighThreshold)
                {
                    period = MovingAverageHighNoise;
                }
                else
                {
                    period = MovingAverageVeryHighNoise;
                }
                if (ProcessingContext.Options.MovingAverageSize > period)
                {
                    period = ProcessingContext.Options.MovingAverageSize;
                }
                samples = smoothData(samples, period); //Moving average spoils the first 10 samples so currently removing them.

                List<int> fullSmoothedLine = new List<int> { StartingRGB, EndRGB, TimeTaken, SampleCount };
                fullSmoothedLine.AddRange(samples);
                smoothedDataTable.Add(fullSmoothedLine.ToArray());

                int maxValue = samples.Max(); // Find the maximum value for overshoot
                int minValue = samples.Min(); // Find the minimum value for undershoot
                                              // Initialise in-use variables
                int transStart = 0;
                int transEnd = 0;
                int initialTransStart = 0;
                int initialTransEnd = 0;
                int perceivedTransStart = 0;
                int perceivedTransEnd = 0;

                double overUnderRGB = 0.0;

                int startMax = samples[5]; // Initialise these variables with a real value 
                int startMin = samples[5]; // Initialise these variables with a real value 
                int endMax = samples[samples.Length - 10]; // Initialise these variables with a real value 
                int endMin = samples[samples.Length - 10]; // Initialise these variables with a real value 

                // Build start min/max to compare against
                for (int l = 0; l < startDelay; l++)
                {
                    if (samples[l] < startMin)
                    {
                        startMin = samples[l];
                    }
                    else if (samples[l] > startMax)
                    {
                        startMax = samples[l];
                    }
                }

                // Build end min/max to compare against
                // Mac fix: use sorted approach for endMin because Mac noise can produce
                // extreme single-sample spikes that make absolute minimum unreliable.
                // Windows can use absolute minimum because its noise floor is lower.
                var endSamples = new List<int>();
                for (int m = samples.Length - 5; m > samples.Length - 300; m--)
                {
                    endSamples.Add(samples[m]);
                    if (samples[m] > endMax)
                    {
                        endMax = samples[m];
                    }
                }
                endSamples.Sort();
                // Use 10th percentile for noise robustness
                int endMinIndex = Math.Max(0, endSamples.Count / 10);
                endMin = endSamples[endMinIndex];

                // Search for where the result starts transitioning - start is almost always less sensitive
                for (int j = 0; j < samples.Length; j++)
                {
                    // Boundary check: forward look needs 156 samples ahead
                    if (j + 156 >= samples.Length) break;
                    if (StartingRGB < EndRGB)
                    {
                        if (samples[j] > (startMax))
                        {
                            if (StartingRGB == 0 && EndRGB <= 51)
                            {
                                // Small from-black transitions (0→26, 0→51): use reduced thresholds
                                // because the total light level change is smaller and noise can
                                // cause startMax to creep up, making normal thresholds too aggressive.
                                if ((samples[j + 50] > (samples[j] + 25) || samples[j + 56] > (samples[j] + 25))
                                    && (samples[j + 100] > (samples[j] + 50) || samples[j + 106] > (samples[j] + 50))
                                    && (samples[j + 125] > (samples[j] + 75) || samples[j + 131] > (samples[j] + 75))
                                    && (samples[j + 150] > (samples[j] + 100) || samples[j + 156] > (samples[j] + 100)))
                                {
                                    transStart = j;
                                    break;
                                }
                                else
                                {
                                    if (samples[j] > startMax)
                                    {
                                        startMax = samples[j];
                                    }
                                }
                            }
                            else
                            {
                                if ((samples[j + 50] > (samples[j] + 50) || samples[j + 56] > (samples[j] + 50))
                                    && (samples[j + 100] > (samples[j] + 100) || samples[j + 106] > (samples[j] + 100))
                                    && (samples[j + 125] > (samples[j] + 100) || samples[j + 131] > (samples[j] + 100))
                                    && (samples[j + 150] > (samples[j] + 100) || samples[j + 156] > (samples[j] + 100)))
                                {
                                    transStart = j;
                                    break;
                                }
                                else
                                {
                                    if (samples[j] > startMax)
                                    {
                                        startMax = samples[j];
                                    }
                                }
                            }
                        }
                    }
                    else
                    {
                        if (samples[j] < (startMin))
                        {
                            if (StartingRGB == 26 && EndRGB == 0)
                            {
                                if ((samples[j + 50] < (samples[j] - 25) || samples[j + 56] < (samples[j] - 25))
                                && (samples[j + 100] < (samples[j] - 50) || samples[j + 106] < (samples[j] - 50))
                                && (samples[j + 125] < (samples[j] - 75) || samples[j + 131] < (samples[j] - 75))
                                && (samples[j + 150] < (samples[j] - 100) || samples[j + 156] < (samples[j] - 100)))
                                {
                                    transStart = j;
                                    break;
                                }
                                else
                                {
                                    if (samples[j] < startMin)
                                    {
                                        startMin = samples[j];
                                    }
                                }
                            }
                            else
                            {
                                if ((samples[j + 50] < (samples[j] - 50) || samples[j + 56] < (samples[j] - 50))
                                    && (samples[j + 100] < (samples[j] - 100) || samples[j + 106] < (samples[j] - 100))
                                    && (samples[j + 125] < (samples[j] - 100) || samples[j + 131] < (samples[j] - 100))
                                    && (samples[j + 150] < (samples[j] - 100) || samples[j + 156] < (samples[j] - 100)))
                                {
                                    transStart = j;
                                    break;
                                }
                                else
                                {
                                    if (samples[j] < startMin)
                                    {
                                        startMin = samples[j];
                                    }
                                }
                            }
                        }
                    }
                }

                // Search for where the result stops transitioning (from the end) - end position is almost always more sensitive hence lower values - also must account for over/undershoot
                for (int j = samples.Length - 1; j >= 0; j--)
                {
                    if (j - 156 < 0) break;
                    if (StartingRGB < EndRGB)
                    {
                        if (maxValue > (endMax + 100)) //Check for overshoot
                        {
                            if (samples[j] > endMax)
                            {
                                if (samples[j - 100] > (samples[j] + 50) && samples[j - 125] > (samples[j] + 50))
                                {
                                    transEnd = j;
                                    break;
                                }
                                else
                                {
                                    if (samples[j] > endMax)
                                    {
                                        endMax = samples[j];
                                    }
                                }
                            }
                        }
                        else
                        {
                            if (samples[j] <= (endMin + 20)) //Check for regular finish point
                            {
                                if (StartingRGB == 0 && EndRGB <= 51)
                                {
                                    // Small from-black transitions (0→26, 0→51): use reduced thresholds
                                    if ((samples[j - 100] < (samples[j] - 25) || samples[j - 106] < (samples[j] - 25))
                                    && (samples[j - 125] < (samples[j] - 50) || samples[j - 131] < (samples[j] - 50))
                                    && (samples[j - 150] < (samples[j] - 75) || samples[j - 156] < (samples[j] - 75)))
                                    {
                                        transEnd = j;
                                        break;
                                    }
                                    else
                                    {
                                        if (samples[j] < endMin)
                                        {
                                            endMin = samples[j];
                                        }
                                    }
                                }
                                else
                                {
                                    if ((samples[j - 100] < (samples[j] - 50) || samples[j - 106] < (samples[j] - 50))
                                    && (samples[j - 125] < (samples[j] - 75) || samples[j - 131] < (samples[j] - 75))
                                    && (samples[j - 150] < (samples[j] - 100) || samples[j - 156] < (samples[j] - 100)))
                                    {
                                        transEnd = j;
                                        break;
                                    }
                                    else
                                    {
                                        if (samples[j] < endMin)
                                        {
                                            endMin = samples[j];
                                        }
                                    }
                                }
                            }
                        }
                    }
                    else
                    {
                        if (minValue < (endMin - 100)) //Check for undershoot
                        {
                            if (samples[j] < endMin)
                            {
                                if (samples[j - 100] < (samples[j] - 50) && samples[j - 125] < (samples[j] - 50))
                                {
                                    transEnd = j;
                                    break;
                                }
                                else
                                {
                                    if (samples[j] < endMin)
                                    {
                                        endMin = samples[j];
                                    }
                                }
                            }
                        }
                        else
                        {
                            if (samples[j] > endMax) //Check for regular finish point
                            {
                                if (StartingRGB == 26 && EndRGB == 0)
                                {
                                    if ((samples[j - 100] > (samples[j] + 25) || samples[j - 106] > (samples[j] + 25))
                                    && (samples[j - 125] > (samples[j] + 50) || samples[j - 131] > (samples[j] + 50))
                                    && (samples[j - 150] > (samples[j] + 75) || samples[j - 156] > (samples[j] + 75)))
                                    {
                                        transEnd = j;
                                        break;
                                    }
                                    else
                                    {
                                        if (samples[j] > endMax)
                                        {
                                            endMax = samples[j];
                                        }
                                    }
                                }
                                else
                                {
                                    if ((samples[j - 100] > (samples[j] + 50) || samples[j - 106] > (samples[j] + 50))
                                    && (samples[j - 125] > (samples[j] + 75) || samples[j - 131] > (samples[j] + 75))
                                    && (samples[j - 150] > (samples[j] + 100) || samples[j - 156] > (samples[j] + 100)))
                                    {
                                        transEnd = j;
                                        break;
                                    }
                                    else
                                    {
                                        if (samples[j] > endMax)
                                        {
                                            endMax = samples[j];
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
                if (transStart <= 0 || transEnd <= transStart)
                {
                    LastProcessingError = $"Unable to find transition boundaries for {StartingRGB}->{EndRGB}.";
                    return null;
                }

                double startAverage = 0;
                double endAverage = 0;
                int avgStart = transStart - 200;
                int avgEnd = transEnd + 400;
                if (transStart < 200)
                {
                    int t = transStart / 5;
                    avgStart = transStart - t;
                }
                if ((samples.Length - transEnd) < 400)
                {
                    int t = (samples.Length - transEnd) / 5;
                    avgEnd = transEnd + t;
                }
                for (int q = 0; q < avgStart; q++)
                {
                    startAverage += samples[q];
                }
                startAverage /= avgStart;
                startAverage = Math.Round(startAverage, 0);
                for (int q = avgEnd; q < samples.Length; q++)
                {
                    endAverage += samples[q];
                }
                endAverage /= (samples.Length - avgEnd);
                endAverage = Math.Round(endAverage, 0);
                int arrSize = (transEnd - transStart + 100);
                if (samples.Length < (transEnd + 100))
                {
                    arrSize = samples.Length - transStart;
                }
                if (arrSize < 110)
                {
                    arrSize = 200;
                }
                int[] transitionSamples = new int[arrSize];
                // Getting min/max from INSIDE the transition window
                if ((transEnd - transStart) != 0)
                {
                    Array.Copy(samples, transStart, transitionSamples, 0, arrSize);
                    maxValue = transitionSamples.Max();
                    minValue = transitionSamples.Min();
                }

                ///////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
                // Overshoot calculations
                double overshootPercent = 0;
                double overshootRGBDiff = 0;
                double peakValue = 0;
                if (StartingRGB < EndRGB)
                {
                    peakValue = maxValue;
                    // Dark to light transition
                    if (maxValue > (endAverage + 100) && maxValue > (processedGamma[EndRGB].LightLevel + 100))
                    {
                        // undershoot may have occurred
                        // convert maxValue to RGB using gamma table
                        for (int i = 0; i < processedGamma.Count; i++)
                        {
                            // Find what RGB value matches or exceeds the peak light reading for this run
                            if (maxValue <= processedGamma[i].LightLevel)
                            {
                                // Check if peak light reading is closer to upper or lower bound value
                                int diff1 = processedGamma[i].LightLevel - maxValue;
                                int diff2 = maxValue - processedGamma[i - 1].LightLevel;
                                if (diff1 < diff2)
                                {
                                    overUnderRGB = processedGamma[i].RGB;
                                }
                                else
                                {
                                    overUnderRGB = processedGamma[i - 1].RGB;
                                }
                                break;
                            }
                            else if (maxValue > processedGamma.Last().LightLevel)
                            {
                                if (maxValue > 65500)
                                {
                                    overUnderRGB = 261;
                                    break;
                                }
                                else
                                {
                                    overUnderRGB = 256;
                                    break;
                                }
                            }
                        }
                        if (overUnderRGB != -1)
                        {
                            overshootRGBDiff = overUnderRGB - EndRGB;
                            double os = 0;
                            if (res.osStyle.endPercent)
                            {
                                os = (overUnderRGB - EndRGB) / EndRGB;
                            }
                            else
                            {
                                double range = EndRGB - StartingRGB;
                                os = overshootRGBDiff / range;
                            }
                            os *= 100;
                            overshootPercent = Math.Round(os, 1);
                        }
                    }
                }
                else
                {
                    peakValue = minValue;
                    // Light to dark transistion
                    if (minValue < (endAverage - 100) && minValue < (processedGamma[EndRGB].LightLevel - 100))
                    {
                        // overshoot may have occurred
                        // convert minValue to RGB using gamma table
                        for (int i = 0; i < processedGamma.Count; i++)
                        {
                            // Find what RGB value matches or exceeds the peak light reading for this run
                            if (minValue <= processedGamma[i].LightLevel)
                            {
                                if (i == 0)
                                {
                                    overUnderRGB = 0;
                                    break;
                                }
                                else
                                {
                                    // Check if peak light reading is closer to upper or lower bound value
                                    int diff1 = processedGamma[i].LightLevel - minValue;
                                    int diff2 = minValue - processedGamma[i - 1].LightLevel;
                                    if (diff1 < diff2)
                                    {
                                        overUnderRGB = processedGamma[i].RGB;
                                    }
                                    else
                                    {
                                        overUnderRGB = processedGamma[i - 1].RGB;
                                    }
                                    break;
                                }
                            }
                        }
                        overshootRGBDiff = EndRGB - overUnderRGB;
                        double os = 0;
                        if (res.osStyle.endPercent)
                        {
                            os = (EndRGB - overUnderRGB) / EndRGB;
                        }
                        else
                        {
                            double range = StartingRGB - EndRGB;
                            os = overshootRGBDiff / range;
                        }
                        os *= 100;
                        overshootPercent = Math.Round(os, 1);
                        if (overshootPercent != 0 && overshootPercent < 1)
                        {
                            overshootPercent = 0;
                        }
                    }
                }

                ///////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
                // INITIAL AND PERCEIVED RESPONSE TIME MEASUREMENTS
                if (StartingRGB < EndRGB)
                {
                    // Setup variables for start/end trigger points
                    double start3, end3, endPer3 = 0;
                    double endOffsetRGB = 0;
                    double RGBTolerance = res.rtStyle.Tolerance;
                    double tol = (RGBTolerance / 100);
                    int tol1 = 25;
                    int tol2 = 50;
                    int tol3 = 75;
                    if (!res.rtStyle.gammaCorrected)
                    {
                        double range3 = (endAverage - startAverage) * tol; // Subtract low value from high value to get light level range
                        start3 = startAverage + range3; // Start trigger value
                        end3 = endAverage - range3;
                        if (peakValue > (endAverage + range3))
                        { endPer3 = endAverage + range3; } // End trigger value
                        else
                        { endPer3 = endAverage - range3; } // End trigger value
                    }
                    else
                    {
                        if (res.rtStyle.percentage)
                        {
                            RGBTolerance = (EndRGB - StartingRGB) * tol;
                            RGBTolerance = Math.Round(RGBTolerance, 0);
                        }
                        endOffsetRGB = EndRGB - RGBTolerance;
                        start3 = processedGamma[Convert.ToInt32(StartingRGB + RGBTolerance)].LightLevel;
                        end3 = processedGamma[Convert.ToInt32(EndRGB - RGBTolerance)].LightLevel;
                        if (overUnderRGB > (EndRGB + RGBTolerance) && overUnderRGB != 0)
                        { endOffsetRGB = EndRGB + RGBTolerance; }
                        else if (overUnderRGB == -1)
                        { endOffsetRGB = EndRGB; }
                        endPer3 = processedGamma[Convert.ToInt32(endOffsetRGB)].LightLevel;
                        if (overUnderRGB == -1)
                        { endPer3 *= 1.02; }

                    }
                    if (endPer3 >= 65520)
                    { endPer3 = 65500; }

                    // Actually find the start/end points
                    for (int j = (transStart - 20); j < (transEnd + 20); j++) // search samples for start & end trigger points
                    {
                        if (samples[j] >= start3 && initialTransStart == 0) // save the FIRST time value exceeds start trigger
                        {
                            if ((samples[j + 50] > (start3 + tol1) || samples[j + 60] > (start3 + tol1))
                                && (samples[j + 100] > (start3 + tol2) || samples[j + 110] > (start3 + tol2))
                                && (samples[j + 150] > (start3 + tol3) || samples[j + 160] > (start3 + tol3)))
                            {
                                initialTransStart = j;
                                perceivedTransStart = j;
                            }
                            else if (j == transEnd)
                            {
                                initialTransStart = transStart;
                                perceivedTransStart = transStart;
                            }
                        }
                        else if (samples[j] >= end3) // Save when value exceeds end trigger then break.
                        {
                            if ((samples[j + 20] > (end3 + tol1) || samples[j + 25] > (end3 + tol1))
                                && (samples[j + 30] > (end3 + tol2) || samples[j + 35] > (end3 + tol2))
                                && (samples[j + 50] > (end3 + tol3) || samples[j + 55] > (end3 + tol3)))
                            {
                                initialTransEnd = j;
                                break;
                            }
                            else if (j == transEnd)
                            {
                                initialTransEnd = transEnd;
                                break;
                            }
                        }
                        else if (j == transEnd)
                        {
                            initialTransEnd = transEnd;
                            break;
                        }
                    }
                    for (int j = (transEnd + 20); j > (transStart - 20); j--) // search samples for end point
                    {
                        if (endOffsetRGB > EndRGB || overUnderRGB == -1 || (endOffsetRGB == 0 && endPer3 > endAverage && overshootPercent > 1)) // Including overshoot in the curve
                        {
                            if (samples[j] >= endPer3)  // add the same sort of more detailed check like complete for finding this
                            {
                                if ((samples[j - 25] > (endPer3 + tol1) || samples[j - 30] > (endPer3 + tol1))
                                && (samples[j - 35] > (endPer3 + tol2) || samples[j - 40] > (endPer3 + tol2)))
                                {
                                    perceivedTransEnd = j;
                                    break;
                                }
                            }
                            else if (j == transStart)
                            {
                                perceivedTransEnd = j;
                                break;
                            }
                        }
                        else // No overshoot found within RGB tolerance
                        {
                            if (samples[j] <= endPer3)
                            {
                                if ((samples[j - 50] < (endPer3 - tol1) || samples[j - 60] < (endPer3 - tol1))
                                && (samples[j - 100] < (endPer3 - tol2) || samples[j - 110] < (endPer3 - tol2))
                                && (samples[j - 150] < (endPer3 - tol3) || samples[j - 160] < (endPer3 - tol3)))
                                {
                                    perceivedTransEnd = j;
                                    break;
                                }
                            }
                            else if (j == transStart)
                            {
                                perceivedTransEnd = j;
                                break;
                            }
                        }
                    }
                    if (perceivedTransEnd < initialTransEnd)
                    { // just in case the two methods differ slightly and perceived would come out as shorter.
                        perceivedTransEnd = initialTransEnd;
                    }
                }
                else
                {
                    // Setup variables for start/end trigger points
                    double start3, end3, endPer3 = 0;
                    double endOffsetRGB = 0;
                    int tol1 = 25;
                    int tol2 = 50;
                    int tol3 = 75;
                    int endTol1 = 25;
                    int endTol2 = 50;
                    int endTol3 = 75;
                    double RGBTolerance = res.rtStyle.Tolerance;
                    double tol = (RGBTolerance / 100);

                    if (!res.rtStyle.gammaCorrected)
                    {
                        double range3 = (startAverage - endAverage) * tol; // Subtract low value from high value to get light level range
                        start3 = startAverage - range3; // Start trigger value
                        end3 = endAverage + range3;
                        if (peakValue < (endAverage - range3))
                        { endPer3 = endAverage - range3; } // End trigger value 
                        else
                        { endPer3 = endAverage + range3; } // End trigger value
                    }
                    else
                    {
                        if (res.rtStyle.percentage)
                        {
                            RGBTolerance = (StartingRGB - EndRGB) * tol;
                            RGBTolerance = Math.Round(RGBTolerance, 0);
                        }
                        endOffsetRGB = EndRGB + RGBTolerance;
                        start3 = processedGamma[Convert.ToInt32(StartingRGB - RGBTolerance)].LightLevel;
                        end3 = processedGamma[Convert.ToInt32(EndRGB + RGBTolerance)].LightLevel;
                        if (overUnderRGB < (EndRGB - RGBTolerance) && overUnderRGB != 0)
                        {
                            endOffsetRGB = EndRGB - RGBTolerance;
                        }
                        endPer3 = processedGamma[Convert.ToInt32(endOffsetRGB)].LightLevel;
                    }

                    if (end3 < (samples.Min() * 1.2))
                    {
                        // Catch for really close to min tolerance levels
                        endTol1 = (int)(((int)end3 - samples.Min()) * 0.1);
                        endTol2 = (int)(((int)end3 - samples.Min()) * 0.2);
                        endTol3 = (int)(((int)end3 - samples.Min()) * 0.3);
                    }

                    for (int j = (transStart - 20); j < (transEnd + 20); j++) // search samples for start point
                    {
                        // check if start/end are inside the bounds
                        if (samples[j] <= start3 && initialTransStart == 0) // save the FIRST time value exceeds start trigger
                        {
                            if ((samples[j + 50] < (start3 - tol1) || samples[j + 60] < (start3 - tol1))
                                && (samples[j + 100] < (start3 - tol2) || samples[j + 110] < (start3 - tol2))
                                && (samples[j + 150] < (start3 - tol3) || samples[j + 160] < (start3 - tol3)))
                            {
                                initialTransStart = j;
                                perceivedTransStart = j;
                            }
                            else if (j == transEnd)
                            {
                                initialTransStart = transStart;
                                perceivedTransStart = transStart;
                            }
                        }
                        else if (samples[j] <= end3) // Save when value exceeds end trigger then break.
                        {
                            if ((samples[j + 50] < (end3 - endTol1) || samples[j + 60] < (end3 - endTol1))
                                && (samples[j + 100] < (end3 - endTol2) || samples[j + 110] < (end3 - endTol2))
                                && (samples[j + 150] < (end3 - endTol3) || samples[j + 160] < (end3 - endTol3)))
                            {
                                initialTransEnd = j;
                                break;
                            }
                            else if (j == transEnd)
                            {
                                initialTransEnd = transEnd;
                                break;
                            }
                        }
                        else if (j == transEnd)
                        {
                            initialTransEnd = transEnd;
                            break;
                        }
                    }
                    for (int j = (transEnd + 20); j > (transStart - 20); j--) // search samples for end point
                    {
                        if ((endOffsetRGB < EndRGB && endOffsetRGB != 0) || (endPer3 < endAverage && endOffsetRGB == 0 && overshootPercent > 1)) // Including undershoot in the curve
                        {
                            if (samples[j] <= endPer3)
                            {
                                if ((samples[j - 20] < (endPer3 - endTol1) || samples[j - 25] < (endPer3 - endTol1))
                                    && (samples[j - 30] < (endPer3 - endTol2) || samples[j - 35] < (endPer3 - endTol2)))
                                {
                                    perceivedTransEnd = j;
                                    break;
                                }
                            }
                            else if (j == transStart)
                            {
                                perceivedTransEnd = j;
                                break;
                            }
                        }
                        else // No overshoot found within RGB tolerance
                        {
                            if (samples[j] >= endPer3)
                            {

                                if ((samples[j - 50] > (endPer3 + tol1) || samples[j - 60] > (endPer3 + tol1))
                                && (samples[j - 100] > (endPer3 + tol2) || samples[j - 110] > (endPer3 + tol2))
                                && (samples[j - 150] > (endPer3 + tol3) || samples[j - 160] > (endPer3 + tol3)))
                                {
                                    perceivedTransEnd = j;
                                    break;
                                }
                            }
                            else if (j == transStart)
                            {
                                perceivedTransEnd = j;
                                break;
                            }
                        }
                    }
                    if (perceivedTransEnd < initialTransEnd)
                    { // just in case the two methods differ slightly and perceived would come out as shorter.
                        perceivedTransEnd = initialTransEnd;
                    }
                }

                double transCount = transEnd - transStart;
                double transTime = (transCount * SampleTime) / 1000;

                // Mac noise filter: prevent noise spikes from being misinterpreted as transitions.
                // Windows doesn't need this because its noise floor is lower.
                if (StartingRGB == 0 && transCount > 0 && transCount < 100)
                {
                    LastProcessingError = $"Transition {StartingRGB}->{EndRGB} has only {transCount} samples, likely noise.";
                    return null;
                }

                double initialTransCount = initialTransEnd - initialTransStart;
                double initialTransTime = (initialTransCount * SampleTime) / 1000;

                double perceivedTransCount = perceivedTransEnd - perceivedTransStart;
                double perceivedTransTime = (perceivedTransCount * SampleTime) / 1000;

                double inputLagTime = (transStart * SampleTime) / 1000;

                double responseTime = Math.Round(transTime, 1);
                double initialResponseTime = Math.Round(initialTransTime, 1);
                double perceivedResponseTime = Math.Round(perceivedTransTime, 1);

                var refreshRate = GetSafeRefreshRate(runSetting);
                double frameTimeScore = 1000 / Convert.ToDouble(refreshRate);
                frameTimeScore = (FrameTimeScoreBase - frameTimeScore) * FrameTimeScoreMultiplier;
                double[] vrrScores = new double[3]; // [0]=IRT, [1]=PRT, [2]=OS
                foreach (VRRKey v in VRRTable)
                {
                    double valueToScore = 0;
                    double distanceToWorst = 0;
                    double Best = v.Best;
                    double Worst = v.Worst;
                    double result = 0;
                    if (v.Type == 0)
                    {
                        valueToScore = initialResponseTime;
                    }
                    else if (v.Type == 1)
                    {
                        valueToScore = perceivedResponseTime - initialResponseTime; 
                    }
                    else if (v.Type == 2)
                    {
                        valueToScore = overshootRGBDiff;
                    }
                    if (valueToScore <= Best)
                    {
                        result = 100;
                    }
                    else if (valueToScore >= Worst)
                    {
                        result = 0;
                    }
                    else
                    {
                        // shifting results to a base of 0 to be able to compute percentage
                        valueToScore -= Best;
                        Worst -= Best;
                        Best -= Best;
                        distanceToWorst = valueToScore / Worst;
                        result = 1 - distanceToWorst;
                        result *= 100;
                    }
                    vrrScores[v.Type] = result;
                }
                double visualResponseRating = frameTimeScore * VrrFrameTimeWeight;
                visualResponseRating += vrrScores[2] * VrrOvershootWeight;
                visualResponseRating += vrrScores[1] * VrrPerceivedWeight;
                visualResponseRating += vrrScores[0] * VrrInitialWeight;
                visualResponseRating = Math.Round(visualResponseRating, 1);

                double inputLag = Math.Round(inputLagTime, 1);


                if (res.osStyle.gammaCorrected && !res.osStyle.endPercent && !res.osStyle.rangePercent)
                {
                    // Standard output with total transition time & gamma corrected overshoot value
                    if (overUnderRGB == -1)
                    {
                        overshootRGBDiff = 100;
                    }
                    double[] completeResult = new double[] { StartingRGB, EndRGB, responseTime, initialResponseTime, perceivedResponseTime, overshootRGBDiff, visualResponseRating, inputLag };
                    processedData.Add(completeResult);

                    return new processedResult {
                        StartingRGB = StartingRGB,
                        EndRGB = EndRGB,
                        SampleTime = SampleTime,
                        perTime = perceivedResponseTime,
                        perStartIndex = perceivedTransStart,
                        perEndIndex = perceivedTransEnd,
                        compTime = responseTime,
                        compStartIndex = transStart,
                        compEndIndex = transEnd,
                        initTime = initialResponseTime,
                        initStartIndex = initialTransStart,
                        initEndIndex = initialTransEnd,
                        Overshoot = overshootRGBDiff,
                        overshootRGB = overshootRGBDiff,
                        visualResponseRating = visualResponseRating,
                        inputLag = inputLag,
                        offset = period
                    };
                }
                else if (res.osStyle.endPercent || res.osStyle.rangePercent)
                {
                    // Standard output with total transition time & overshoot light level percentage
                    double os = 0;
                    if (res.osStyle.gammaCorrected)
                    {
                        peakValue = overUnderRGB;
                        endAverage = EndRGB;
                        startAverage = StartingRGB;
                    }
                    os = overshootPercent;
                    double[] completeResult = new double[] { StartingRGB, EndRGB, responseTime, initialResponseTime, perceivedResponseTime, os, visualResponseRating, inputLag };
                    processedData.Add(completeResult);
                    return new processedResult
                    {
                        StartingRGB = StartingRGB,
                        EndRGB = EndRGB,
                        SampleTime = SampleTime,
                        perTime = perceivedResponseTime,
                        perStartIndex = perceivedTransStart,
                        perEndIndex = perceivedTransEnd,
                        compTime = responseTime,
                        compStartIndex = transStart,
                        compEndIndex = transEnd,
                        initTime = initialResponseTime,
                        initStartIndex = initialTransStart,
                        initEndIndex = initialTransEnd,
                        Overshoot = os,
                        overshootRGB = overshootRGBDiff,
                        visualResponseRating = visualResponseRating,
                        inputLag = inputLag,
                        offset = period
                    };
                }
                else
                {
                    // Standard output with total transition time & gamma corrected overshoot percentage
                    double[] completeResult = new double[] { StartingRGB, EndRGB, responseTime, initialResponseTime, perceivedResponseTime, overshootPercent, visualResponseRating, inputLag };
                    processedData.Add(completeResult);

                    return new processedResult
                    {
                        StartingRGB = StartingRGB,
                        EndRGB = EndRGB,
                        SampleTime = SampleTime,
                        perTime = perceivedResponseTime,
                        perStartIndex = perceivedTransStart,
                        perEndIndex = perceivedTransEnd,
                        compTime = responseTime,
                        compStartIndex = transStart,
                        compEndIndex = transEnd,
                        initTime = initialResponseTime,
                        initStartIndex = initialTransStart,
                        initEndIndex = initialTransEnd,
                        Overshoot = overshootPercent,
                        overshootRGB = overshootRGBDiff,
                        visualResponseRating = visualResponseRating,
                        inputLag = inputLag,
                        offset = period
                    };
                }
            }
            catch (Exception procEx)
            {
                LastProcessingError = procEx.ToString();
                System.Diagnostics.Debug.WriteLine($"ProcessResponseTimeData error: {procEx.Message}");
                return null;
            }
        }

        
        public List<List<processedResult>> ProcessAllResults(List<List<rawResultData>> data, resultSelection res, int startDelay, List<gammaResult> processedGamma, runSettings runSetting)
        {
            List<List<processedResult>> multipleProcessedResults = new List<List<processedResult>>();
            for (int k = 0; k < data.Count; k++)
            {
                List<processedResult> processedResults = new List<processedResult>();
                for (int i = 0; i < data[k].Count; i++)
                {
                    resultSelection resSel = new resultSelection
                    {
                        arrayIndex = k,
                        resultIndex = i,
                        rtStyle = res.rtStyle,
                        osStyle = res.osStyle,
                    };
                    processedResult procRes = ProcessResponseTimeData(data, resSel, startDelay, processedGamma, runSetting);
                    if (procRes == null)
                    {
                        procRes = new processedResult
                        {
                            StartingRGB = data[k][i].StartingRGB,
                            EndRGB = data[k][i].EndRGB,
                            SampleTime = 0,
                            perTime = 0,
                            perStartIndex = 0,
                            perEndIndex = 0,
                            compTime = 0,
                            compStartIndex = 0,
                            compEndIndex = 0,
                            initTime = 0,
                            initStartIndex = 0,
                            initEndIndex = 0,
                            Overshoot = 0,
                            overshootRGB = 0,
                            visualResponseRating = 0,
                            inputLag = 0,
                            offset = 0
                        };
                    }
                    processedResults.Add(procRes);
                }
                multipleProcessedResults.Add(processedResults);
            }
            return multipleProcessedResults;
        }

        public static double GetMedian(double[] sourceNumbers)
        {
            //Framework 2.0 version of this method. there is an easier way in F4        
            if (sourceNumbers == null || sourceNumbers.Length == 0)
                throw new System.Exception("Median of empty array not defined.");

            //make sure the list is sorted, but use a new array
            double[] sortedPNumbers = (double[])sourceNumbers.Clone();
            Array.Sort(sortedPNumbers);

            //get the median
            int size = sortedPNumbers.Length;
            int mid = size / 2;
            double median = (size % 2 != 0) ? (double)sortedPNumbers[mid] : ((double)sortedPNumbers[mid] + (double)sortedPNumbers[mid - 1]) / 2;
            return median;
        }
        public List<processedResult> AverageMultipleRuns(List<List<processedResult>> multipleRunData, osMethods os)
        {
            int resultCount = multipleRunData[0].Count();            
            List<processedResult> averageData = new List<processedResult>();

            // Average the data, excluding outliers
            for (int k = 0; k < resultCount; k++)
            {
                processedResult res = new processedResult();
                List<double> rTLine = new List<double>();
                List<double> initRTLine = new List<double>();
                List<double> perRTLine = new List<double>();
                List<double> oSLine = new List<double>();
                List<double> vrrLine = new List<double>();
                List<double> iLLine = new List<double>();
                foreach (var list in multipleRunData)
                {
                    rTLine.Add(list[k].compTime);
                    initRTLine.Add(list[k].initTime);
                    perRTLine.Add(list[k].perTime);
                    oSLine.Add(list[k].Overshoot);
                    vrrLine.Add(list[k].visualResponseRating);
                    iLLine.Add(list[k].inputLag);
                }
                double rtMedian = GetMedian(rTLine.ToArray());
                double initRtMedian = GetMedian(initRTLine.ToArray());
                double perRtMedian = GetMedian(perRTLine.ToArray());
                double osMedian = GetMedian(oSLine.ToArray());
                double vrrMedian = GetMedian(vrrLine.ToArray());
                double ilMedian = GetMedian(iLLine.ToArray());
                int validTimeResults = 0;
                int validInitialTimeResults = 0;
                int validPerceivedTimeResults = 0;
                int validOvershootResults = 0;
                int validVRRResults = 0;
                int validILResults = 0;
                foreach (var o in multipleRunData)
                {
                    if ((o[k].compTime < (rtMedian * (2 - OutlierMedianFactor)) && o[k].compTime > (rtMedian * OutlierMedianFactor)) || multipleRunData.Count < 3)
                    {
                        res.compTime += o[k].compTime;
                        validTimeResults++;
                    }
                    if ((o[k].initTime < (initRtMedian * (2 - OutlierMedianFactor)) && o[k].initTime > (initRtMedian * OutlierMedianFactor)) || multipleRunData.Count < 3)
                    {
                        res.initTime += o[k].initTime;
                        validInitialTimeResults++;
                    }
                    if ((o[k].perTime < (perRtMedian * (2 - OutlierMedianFactor)) && o[k].perTime > (perRtMedian * OutlierMedianFactor)) || multipleRunData.Count < 3)
                    {
                        res.perTime += o[k].perTime;
                        validPerceivedTimeResults++;
                    }
                    if ((o[k].Overshoot < (osMedian * (2 - OutlierMedianFactor)) && o[k].Overshoot > (osMedian * OutlierMedianFactor) && o[k].Overshoot != 0) || multipleRunData.Count < 3)
                    {
                        res.Overshoot += o[k].Overshoot;
                        validOvershootResults++;
                    }
                    if ((o[k].visualResponseRating < (vrrMedian * (2 - OutlierMedianFactor)) && o[k].visualResponseRating > (vrrMedian * OutlierMedianFactor)) || multipleRunData.Count < 3)
                    {
                        res.visualResponseRating += o[k].visualResponseRating;
                        validVRRResults++;
                    }
                    if ((o[k].inputLag < (ilMedian * (2 - OutlierMedianFactor)) && o[k].inputLag > (ilMedian * OutlierMedianFactor)) || multipleRunData.Count < 3)
                    {
                        res.inputLag += o[k].inputLag;
                        validILResults++;
                    }
                }
                res.StartingRGB = multipleRunData[0][k].StartingRGB;
                res.EndRGB = multipleRunData[0][k].EndRGB;
                res.compTime = validTimeResults > 0 ? Math.Round(res.compTime / validTimeResults, 1) : 0;
                res.initTime = validInitialTimeResults > 0 ? Math.Round(res.initTime / validInitialTimeResults, 1) : 0;
                res.perTime = validPerceivedTimeResults > 0 ? Math.Round(res.perTime / validPerceivedTimeResults, 1) : 0;
                if (res.Overshoot != 0 && validOvershootResults > 0)
                {
                    res.Overshoot = res.Overshoot / validOvershootResults;
                    if (os.gammaCorrected && (!os.endPercent || !os.rangePercent))
                    {
                        res.Overshoot = Math.Round(res.Overshoot, 0);
                    }
                    else
                    {
                        res.Overshoot = Math.Round(res.Overshoot, 1);
                    }
                }
                res.visualResponseRating = validVRRResults > 0 ? Math.Round(res.visualResponseRating / validVRRResults, 1) : 0;
                res.inputLag = validILResults > 0 ? Math.Round(res.inputLag / validILResults, 1) : 0;
                averageData.Add(res);
            }
            return averageData;
        }

        public List<List<rawResultData>> SmoothAllData(List<List<rawResultData>> rawData)
        {
            List<List<rawResultData>> smoothedData = new List<List<rawResultData>>();
            foreach (List<rawResultData> res in rawData)
            {
                List<ProcessData.rawResultData> tempSmoothed = new List<rawResultData>();
                foreach (rawResultData raw in res)
                {
                    int[] samples = raw.Samples.ToArray();
                    // Clean up flicker noise before filtering regular noise
                    CulledSamples culledSamples = CullBacklightFlicker(samples);
                    Array.Copy(culledSamples.sampleArray, samples, culledSamples.sampleArray.Length);
                    int period = DefaultSmoothPeriod;
                    int noise = raw.noiseLevel;
                    int[] smoothedSamples = smoothData(samples, period);
                    rawResultData d = new rawResultData
                    {
                        StartingRGB = raw.StartingRGB,
                        EndRGB = raw.EndRGB,
                        SampleCount = raw.SampleCount,
                        TimeTaken = raw.TimeTaken,
                        SampleTime = raw.SampleTime,
                        Samples = smoothedSamples.ToList()
                    };
                    tempSmoothed.Add(d);
                }
                smoothedData.Add(tempSmoothed);

            }
            return smoothedData;
        }


        public static bool checkForABL(List<List<rawResultData>> rawResults, List<List<processedResult>> processedResults)
        {
            bool ABLFound = false;
            if (rawResults.Count == 0 || processedResults.Count == 0)
            {
                return ABLFound;
            }
            foreach (var item in rawResults[0])
            {
                if (item.StartingRGB == 0 && item.EndRGB > 203) // pick only the two highest change results to check
                {
                    foreach (var processed in processedResults[0])
                    {
                        if (processed.StartingRGB == 0 && processed.EndRGB == item.EndRGB)
                        {
                            try
                            {
                                if (processed.initTime < 2)
                                {
                                    int startAvg = 0;
                                    int midAvg = 0;
                                    int endAvg = 0;
                                    int delta = 1000;
                                    int numOfSamples = 250;
                                    ProcessData pd = new ProcessData();
                                    List<int> smoothedSamples = pd.smoothData(item.Samples.ToArray(), processed.offset).ToList();
                                    for (int i = processed.initEndIndex; i < processed.initEndIndex + numOfSamples; i++)
                                    {
                                        startAvg += smoothedSamples[i];
                                    }
                                    int midPoint = (smoothedSamples.Count - processed.initEndIndex) /2;
                                    if (midPoint + numOfSamples < smoothedSamples.Count - 1)
                                    {
                                        for (int i = midPoint; i < midPoint + numOfSamples; i++)
                                        {
                                            midAvg += smoothedSamples[i];
                                        }
                                    }
                                    else { midAvg = endAvg; }
                                    for (int i = smoothedSamples.Count - 1; i > smoothedSamples.Count - numOfSamples; i--)
                                    {
                                        endAvg += smoothedSamples[i];
                                    }
                                    startAvg /= numOfSamples;
                                    midAvg /= numOfSamples;
                                    endAvg /= numOfSamples;
                                    if ((startAvg - endAvg) > delta)
                                    {
                                        if ((midAvg - endAvg) > (delta/2))
                                        { 
                                            // Might be a pointless check, but only return true for OLEDs.
                                            ABLFound = true; 
                                            return ABLFound;
                                        }
                                    }
                                }
                            }
                        catch (Exception ex)
                        {
                            System.Diagnostics.Debug.WriteLine($"checkForABL error: {ex.Message}");
                        }
                        }
                    }
                }
            }

            return ABLFound;
        }

/////////////////////////////////////////////////////////////////////////////
//              Input Lag
////////////////////////////////////////////////////////////////////////////


        public class rawInputLagResult
        {
            public double ClickTime { get; set; }
            public float FrameTime { get; set; }
            public int TimeTaken { get; set; }
            public int SampleCount { get; set; }
            public double SampleTime { get; set; }
            public List<int> Samples { get; set; }
        }

        public class inputLagResult
        {
            public int shotNumber { get; set; }
            public double clickTimeMs { get; set; }
            public double frameTimeMs { get; set; }
            public double inputLag { get; set; }
            public double totalInputLag { get; set; }
            public double onDisplayLatency { get; set; }
        }

        public class averageInputLagResult
        {
            public double AVG { get; set; }
            public double MIN { get; set; }
            public double MAX { get; set; }
        }

        public class averagedInputLag
        {
            public List<inputLagResult> inputLagResults { get; set; }
            public averageInputLagResult ClickTime { get; set; }
            public averageInputLagResult FrameTime { get; set; }
            public averageInputLagResult onDisplayLatency { get; set; }
            public averageInputLagResult totalInputLag { get; set; }
        }

        public static List<inputLagResult> processInputLagData(List<rawInputLagResult> inputLagRawData)
        {
            List<inputLagResult> inputLagProcessed = new List<inputLagResult>();

            int shotNumber = 1;
            foreach (rawInputLagResult item in inputLagRawData)
            {
                // Save start, end, time and sample count then clear the values from the array
                double ClickTime = item.ClickTime;
                float FrameTime = item.FrameTime;
                int TimeTaken = item.TimeTaken;
                int SampleCount = item.SampleCount;
                int[] samples = item.Samples.ToArray();

                double SampleTime = ((double)TimeTaken / (double)SampleCount); // Get the time taken between samples

                // Initialise in-use variables
                int transStart = 0;

                int startMax = samples[5]; // Initialise these variables with a real value 
                int startMin = samples[5]; // Initialise these variables with a real value 
                int endMax = samples[samples.Length - 10]; // Initialise these variables with a real value 
                int endMin = samples[samples.Length - 10]; // Initialise these variables with a real value 

                // Build start min/max to compare against
                for (int l = 0; l < 50; l++)
                {
                    if (samples[l] < startMin)
                    {
                        startMin = samples[l];
                    }
                    else if (samples[l] > startMax)
                    {
                        startMax = samples[l];
                    }
                }

                

                // Search for where the result starts transitioning - start is almost always less sensitive
                for (int j = 0; j < samples.Length; j++)
                {
                    if (samples[j] > (startMax))
                    {
                        if ((samples[j + 50] > (samples[j] + 50) || samples[j + 56] > (samples[j] + 50))
                             && (samples[j + 100] > (samples[j] + 100) || samples[j + 106] > (samples[j] + 100))
                             && (samples[j + 125] > (samples[j] + 100) || samples[j + 131] > (samples[j] + 100))
                             && (samples[j + 150] > (samples[j] + 100) || samples[j + 156] > (samples[j] + 100))) // check the trigger point is actually the trigger and not noise
                        {
                            transStart = j;
                            break;
                        }
                        else
                        {
                            if (samples[j] > startMax)
                            {
                                startMax = samples[j];
                            }
                        }
                    }
                }

                double clickTimeMs = ClickTime;
                clickTimeMs /= 1000;
                double transTime = (transStart * SampleTime) / 1000;
                double inputLag = Math.Round(transTime, 3);

                double totalInputLag = (ClickTime + (transStart * SampleTime)) / 1000;
                totalInputLag = Math.Round(totalInputLag, 3);

                double onDisplayLag = inputLag - FrameTime;

                if (clickTimeMs == totalInputLag || onDisplayLag < 0)
                {
                    clickTimeMs = 0;
                    FrameTime = 0;
                    inputLag = 0;
                    totalInputLag = 0;
                    onDisplayLag = 0;
                }

                inputLagResult completeResult = new inputLagResult { shotNumber = shotNumber, clickTimeMs = clickTimeMs, frameTimeMs = Convert.ToDouble(FrameTime), inputLag = inputLag, totalInputLag = totalInputLag, onDisplayLatency = onDisplayLag};
                inputLagProcessed.Add(completeResult);
                shotNumber++;
            }
            return inputLagProcessed;
        }

        public static averagedInputLag AverageInputLagResults(List<rawInputLagResult> inputLagData)
        {
            averagedInputLag inputLagProcessed = new averagedInputLag();

            List<inputLagResult> processedResults = processInputLagData(inputLagData);
            if (processedResults.Count == 0)
            {
                throw new Exception("Processing Failed");
            }

            List<inputLagResult> clearedResults = inputLagOutlierRejection(processedResults);

            inputLagProcessed.inputLagResults = clearedResults;

            // convert to double array for each type of average
            inputLagProcessed.ClickTime = new averageInputLagResult { AVG=0, MIN=double.MaxValue, MAX=0};
            inputLagProcessed.FrameTime = new averageInputLagResult { AVG = 0, MIN = double.MaxValue, MAX = 0 };
            inputLagProcessed.onDisplayLatency = new averageInputLagResult { AVG = 0, MIN = double.MaxValue, MAX = 0 };
            inputLagProcessed.totalInputLag = new averageInputLagResult { AVG = 0, MIN = double.MaxValue, MAX = 0 };
            for (int i = 0; i < inputLagProcessed.inputLagResults.Count; i++)
            {
                inputLagProcessed.ClickTime.AVG += inputLagProcessed.inputLagResults[i].clickTimeMs;
                inputLagProcessed.FrameTime.AVG += inputLagProcessed.inputLagResults[i].frameTimeMs;
                inputLagProcessed.onDisplayLatency.AVG += inputLagProcessed.inputLagResults[i].onDisplayLatency;
                inputLagProcessed.totalInputLag.AVG += inputLagProcessed.inputLagResults[i].totalInputLag;
                if (inputLagProcessed.inputLagResults[i].clickTimeMs < inputLagProcessed.ClickTime.MIN)
                {
                    inputLagProcessed.ClickTime.MIN = inputLagProcessed.inputLagResults[i].clickTimeMs;
                }
                else if (inputLagProcessed.inputLagResults[i].clickTimeMs > inputLagProcessed.ClickTime.MAX)
                {
                    inputLagProcessed.ClickTime.MAX = inputLagProcessed.inputLagResults[i].clickTimeMs;
                }
                if (inputLagProcessed.inputLagResults[i].frameTimeMs < inputLagProcessed.FrameTime.MIN)
                {
                    inputLagProcessed.FrameTime.MIN = inputLagProcessed.inputLagResults[i].frameTimeMs;
                }
                else if (inputLagProcessed.inputLagResults[i].frameTimeMs > inputLagProcessed.FrameTime.MAX)
                {
                    inputLagProcessed.FrameTime.MAX = inputLagProcessed.inputLagResults[i].frameTimeMs;
                }
                if (inputLagProcessed.inputLagResults[i].onDisplayLatency < inputLagProcessed.onDisplayLatency.MIN)
                {
                    inputLagProcessed.onDisplayLatency.MIN = inputLagProcessed.inputLagResults[i].onDisplayLatency;
                }
                else if (inputLagProcessed.inputLagResults[i].onDisplayLatency > inputLagProcessed.onDisplayLatency.MAX)
                {
                    inputLagProcessed.onDisplayLatency.MAX = inputLagProcessed.inputLagResults[i].onDisplayLatency;
                }
                if (inputLagProcessed.inputLagResults[i].totalInputLag < inputLagProcessed.totalInputLag.MIN)
                {
                    inputLagProcessed.totalInputLag.MIN = inputLagProcessed.inputLagResults[i].totalInputLag;
                }
                else if (inputLagProcessed.inputLagResults[i].totalInputLag > inputLagProcessed.totalInputLag.MAX)
                {
                    inputLagProcessed.totalInputLag.MAX = inputLagProcessed.inputLagResults[i].totalInputLag;
                }
            }
            inputLagProcessed.ClickTime.AVG /= inputLagProcessed.inputLagResults.Count;
            inputLagProcessed.ClickTime.AVG = Math.Round(inputLagProcessed.ClickTime.AVG, 3);
            inputLagProcessed.FrameTime.AVG /= inputLagProcessed.inputLagResults.Count;
            inputLagProcessed.FrameTime.AVG = Math.Round(inputLagProcessed.FrameTime.AVG, 3);
            inputLagProcessed.onDisplayLatency.AVG /= inputLagProcessed.inputLagResults.Count;
            inputLagProcessed.onDisplayLatency.AVG = Math.Round(inputLagProcessed.onDisplayLatency.AVG, 3);
            inputLagProcessed.totalInputLag.AVG /= inputLagProcessed.inputLagResults.Count;
            inputLagProcessed.totalInputLag.AVG = Math.Round(inputLagProcessed.totalInputLag.AVG, 3);
            return inputLagProcessed;
        }

        public static List<inputLagResult> inputLagOutlierRejection(List<inputLagResult> res)
        {
            if (res == null || res.Count < 3)
                return res.Where(i => i.onDisplayLatency != 0).ToList();

            // First pass: remove zero values
            var validResults = res.Where(i => i.onDisplayLatency != 0).ToList();
            if (validResults.Count < 3)
                return validResults;

            // IQR-based outlier rejection on onDisplayLatency
            var latencies = validResults.Select(i => i.onDisplayLatency).OrderBy(x => x).ToList();
            int q1Index = latencies.Count / 4;
            int q3Index = (latencies.Count * 3) / 4;
            double q1 = latencies[q1Index];
            double q3 = latencies[q3Index];
            double iqr = q3 - q1;
            double lowerBound = q1 - 1.5 * iqr;
            double upperBound = q3 + 1.5 * iqr;

            return validResults.Where(i => i.onDisplayLatency >= lowerBound && i.onDisplayLatency <= upperBound).ToList();
        }

        /// <summary>
        /// High-level entry point: process a flat list of raw results, returning one processedResult per unique transition.
        /// Groups repeated runs and averages them before returning. Suitable for calling from the Mac app ViewModel.
        /// </summary>
        /// <param name="rawData">All raw result rows parsed from a RAW CSV file.</param>
        /// <param name="gammaData">Gamma calibration rows (may be empty).</param>
        /// <param name="settings">The run settings embedded in the CSV.</param>
        /// <returns>A list of averaged, processed results — one per unique Start→End RGB pair.</returns>
        public static List<processedResult> ProcessAll(
            IReadOnlyList<rawResultData> rawData,
            IReadOnlyList<gammaResult> gammaData,
            runSettings settings,
            IReadOnlyList<int[]> gammaRawRows = null)
        {
            if (rawData == null || rawData.Count == 0)
                return new List<processedResult>();

            settings = NormalizeRunSettings(settings);
            var processor = new ProcessData();

            // Build gamma table: prefer pre-processed gammaData, fall back to building from raw rows
            List<gammaResult> gamma;
            if (gammaData != null && gammaData.Count > 0)
            {
                gamma = gammaData.ToList();
            }
            else if (gammaRawRows != null && gammaRawRows.Count > 0)
            {
                var built = processor.processGammaTable(gammaRawRows.ToList(), rawData.ToList());
                gamma = built ?? new List<gammaResult>();
            }
            else
            {
                gamma = new List<gammaResult>();
            }

            // Group by transition key, preserving original order
            var groups = rawData
                .GroupBy(r => (r.StartingRGB, r.EndRGB))
                .ToList();

            // Build the nested structure expected by ProcessResponseTimeData
            // Each outer list = one "run group"; inner list = transitions
            var outerList = new List<List<rawResultData>>();
            foreach (var group in groups)
            {
                foreach (var run in group)
                {
                    var runList = new List<rawResultData>(1) { run };
                    outerList.Add(runList);
                }
            }

            // Compute start delay from test latency if settings exist
            int startDelay = DefaultStartDelay;

            var output = new List<processedResult>();
            foreach (var group in groups)
            {
                var runResults = new List<processedResult>();
                foreach (var run in group)
                {
                    // Find index of this run inside outerList
                    int outerIdx = outerList.FindIndex(ol => ReferenceEquals(ol[0], run));
                    if (outerIdx < 0) continue;

                    var sel = new resultSelection
                    {
                        arrayIndex = outerIdx,
                        resultIndex = 0,
                        rtStyle = settings?.rtMethod,
                        osStyle = settings?.osMethod
                    };

                    try
                    {
                        var result = processor.ProcessResponseTimeData(outerList, sel, startDelay, gamma, settings);
                        if (result != null)
                            runResults.Add(result);
                    }
                    catch (Exception ex)
                    {
                        LastProcessingError = ex.ToString();
                        System.Diagnostics.Debug.WriteLine($"ProcessAll skipping bad sample: {ex.Message}");
                    }
                }

                if (runResults.Count == 0) continue;

                // Average runs with median-based outlier rejection (same as AverageMultipleRuns)
                var avg = new processedResult
                {
                    StartingRGB = group.Key.StartingRGB,
                    EndRGB = group.Key.EndRGB
                };

                if (runResults.Count < 3)
                {
                    // Not enough data for outlier rejection, use simple average
                    avg.compTime = Math.Round(runResults.Average(r => r.compTime), 1);
                    avg.initTime = Math.Round(runResults.Average(r => r.initTime), 1);
                    avg.perTime = Math.Round(runResults.Average(r => r.perTime), 1);
                    avg.Overshoot = Math.Round(runResults.Average(r => r.Overshoot), 1);
                    avg.visualResponseRating = Math.Round(runResults.Average(r => r.visualResponseRating), 1);
                    avg.inputLag = Math.Round(runResults.Average(r => r.inputLag), 1);
                }
                else
                {
                    // Median-based outlier rejection: exclude values outside ±20% of median
                    double rtMedian = GetMedian(runResults.Select(r => r.compTime).ToArray());
                    double initRtMedian = GetMedian(runResults.Select(r => r.initTime).ToArray());
                    double perRtMedian = GetMedian(runResults.Select(r => r.perTime).ToArray());
                    double osMedian = GetMedian(runResults.Select(r => r.Overshoot).ToArray());
                    double vrrMedian = GetMedian(runResults.Select(r => r.visualResponseRating).ToArray());
                    double ilMedian = GetMedian(runResults.Select(r => r.inputLag).ToArray());

                    var validRT = runResults.Where(r => r.compTime >= rtMedian * OutlierMedianFactor && r.compTime <= rtMedian * (2 - OutlierMedianFactor)).ToList();
                    var validInitRT = runResults.Where(r => r.initTime >= initRtMedian * OutlierMedianFactor && r.initTime <= initRtMedian * (2 - OutlierMedianFactor)).ToList();
                    var validPerRT = runResults.Where(r => r.perTime >= perRtMedian * OutlierMedianFactor && r.perTime <= perRtMedian * (2 - OutlierMedianFactor)).ToList();
                    var validOS = runResults.Where(r => r.Overshoot != 0 && r.Overshoot >= osMedian * OutlierMedianFactor && r.Overshoot <= osMedian * (2 - OutlierMedianFactor)).ToList();
                    var validVRR = runResults.Where(r => r.visualResponseRating >= vrrMedian * OutlierMedianFactor && r.visualResponseRating <= vrrMedian * (2 - OutlierMedianFactor)).ToList();
                    var validIL = runResults.Where(r => r.inputLag >= ilMedian * OutlierMedianFactor && r.inputLag <= ilMedian * (2 - OutlierMedianFactor)).ToList();

                    avg.compTime = Math.Round(validRT.Count > 0 ? validRT.Average(r => r.compTime) : runResults.Average(r => r.compTime), 1);
                    avg.initTime = Math.Round(validInitRT.Count > 0 ? validInitRT.Average(r => r.initTime) : runResults.Average(r => r.initTime), 1);
                    avg.perTime = Math.Round(validPerRT.Count > 0 ? validPerRT.Average(r => r.perTime) : runResults.Average(r => r.perTime), 1);
                    avg.Overshoot = Math.Round(validOS.Count > 0 ? validOS.Average(r => r.Overshoot) : runResults.Average(r => r.Overshoot), 1);
                    avg.visualResponseRating = Math.Round(validVRR.Count > 0 ? validVRR.Average(r => r.visualResponseRating) : runResults.Average(r => r.visualResponseRating), 1);
                    avg.inputLag = Math.Round(validIL.Count > 0 ? validIL.Average(r => r.inputLag) : runResults.Average(r => r.inputLag), 1);
                }
                output.Add(avg);
            }

            return output;
        }

        private static runSettings NormalizeRunSettings(runSettings settings)
        {
            settings ??= new runSettings();

            if (settings.RefreshRate <= 0)
            {
                settings.RefreshRate = settings.FPSLimit > 0 ? settings.FPSLimit : 60;
            }

            if (settings.FPSLimit <= 0)
            {
                settings.FPSLimit = settings.RefreshRate;
            }

            settings.rtMethod ??= new rtMethods
            {
                Name = "RGB 10 Tolerance",
                Tolerance = 10,
                gammaCorrected = true,
                percentage = false
            };

            settings.osMethod ??= new osMethods
            {
                Name = "RGB Values",
                endPercent = false,
                rangePercent = false,
                gammaCorrected = true
            };

            return settings;
        }

        private static int GetSafeRefreshRate(runSettings runSetting)
        {
            if (runSetting?.RefreshRate > 0)
            {
                return runSetting.RefreshRate;
            }

            if (runSetting?.FPSLimit > 0)
            {
                return runSetting.FPSLimit;
            }

            return 60;
        }

    }
}
