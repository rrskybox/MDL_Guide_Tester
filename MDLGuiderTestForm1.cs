using MaxIm;


namespace MDL_Guide_Tester
{
    public partial class MDLGuiderTestForm1 : Form
    {

        public enum CalibrationState
        {
            NotCalibrated = 0,
            Calibrating = 1,
            CalibrationSuccessful = 2,
            CalibrationFailed = 3
        }

        public MDLGuiderTestForm1()
        {
            InitializeComponent();
            this.Text = "MDL Guiding Tester Version " + SelfVersion;
            ConnectButton.Text = "Connect";
            ConnectButton.BackColor = Color.Pink;
            ConnectButton.ForeColor = Color.Black;
            IsConnected = false;
            HardwareInitialization();
            CalStatusBox.Text = ReadCalibrationStatus();
        }

        public List<string> logList = new List<string>();
        public int MainFilterNumber { get; set; } = 0;
        public double GuiderDuration { get; set; } = 1;
        public int GuiderBinning { get; set; } = 1;
        public bool IsConnected { get; set; } = false;
        public MaxIm.Application maximApp;
        public MaxIm.CCDCamera maximCam;

        public void HardwareInitialization()
        {
            //Open Maxim objects -- camera and application
            //Only do this once -- MaxIm attached different hardware to each instantiation for some reason.
            try
            {
                maximApp = new MaxIm.Application();
                maximCam = new MaxIm.CCDCamera();
            }
            catch (Exception ex)
            {
                LogIt("MDL COM Connection Failed -- " + ex.Message);
                return;
            }
            LogIt("MDL Version " + maximApp.Version + " COM Connection Passed");
        }


        private void ConnectButton_Click(object sender, EventArgs e)
        {
            LogIt("\r\n");
            LogIt("Connection Test");

            //
            //This routine automates a complete guider calibration in Maxim DL, i.e. guider and AO-X
            //

            LogIt("MDL Connection Test:");
            //Connect Maxim

            if (!IsConnected)
            {
                LogIt("Camera Connection Test:");

                maximCam.LinkEnabled = BoolToSbyte(true);
                if (SbyteToBool(maximCam.LinkEnabled))
                    LogIt("Camera Connection Passed");
                else
                {
                    LogIt("Camera Connection Failed");
                    return;
                }
                while (maximCam.CameraStatus != CameraStatusCode.csIdle)
                    Thread.Sleep(500);
                LogIt("Mount Connection Test:");
                //Connect mount (via TSX ASCOM2X Adapter)
                try
                {
                    maximApp.TelescopeConnected = BoolToSbyte(true);
                }
                catch (Exception ex)
                {
                    LogIt("Mount connection Exception " + ex.Message);
                }
                if (!SbyteToBool(maximApp.TelescopeConnected))
                    LogIt("Mount connection Failed");
                else
                    LogIt("Mount connection Test Passed");
                //Read in filter names
                List<string> filterNames = GetFilterNames();
                FilterListBox.Items.Clear();
                foreach (string filterName in filterNames)
                    FilterListBox.Items.Add(filterName);
                ConnectButton.Text = "Disconnect";
                ConnectButton.BackColor = Color.Green;
                ConnectButton.ForeColor = Color.WhiteSmoke;
                IsConnected = true;
                //Insert wait if wanted
                CalStatusBox.Text = ReadCalibrationStatus();
            }
            else //Disconnect
            {
                LogIt("Mount Disonnection Test:");
                //Connect mount (via TSX ASCOM2X Adapter)
                try
                {
                    maximApp.TelescopeConnected = BoolToSbyte(false);
                }
                catch (Exception ex)
                {
                    LogIt("Mount Disconnection Exception " + ex.Message);
                }

                //Race Condition test loop
                double iSecStart = DateTime.Now.TimeOfDay.TotalMilliseconds;
                while (SbyteToBool(maximApp.TelescopeConnected))
                {
                    Thread.Sleep(10);
                }
                double iSpan = DateTime.Now.TimeOfDay.TotalMilliseconds - iSecStart;
                //end Race Condition test loop

                if (!SbyteToBool(maximApp.TelescopeConnected))
                    LogIt("Mount Disconnection Test Passed at " + iSpan.ToString("0") + " msec");
                else
                    LogIt("Mount Disconnection Failed");

                LogIt("Camera Disconnection Test:");

                maximCam.LinkEnabled = BoolToSbyte(false);
                if (!SbyteToBool(maximCam.LinkEnabled))
                    LogIt("Camera Disconnection Test Passed");
                else
                {
                    LogIt("Camera Disonnection Test Failed");
                    return;
                }
                ConnectButton.Text = "Connect";
                ConnectButton.BackColor = Color.Pink;
                ConnectButton.ForeColor = Color.Black;
                IsConnected = false;

                //Insert wait if wanted
                CalStatusBox.Text = ReadCalibrationStatus();

            }
            return;
        }

        private void LocateTestButton_Click(object sender, EventArgs e)
        {
            LogIt("\r\n");
            LogIt("Locate Guide Star Test");
            double duration = (double)ExposureBox.Value; ; //Exposure length in seconds
            int binning = GetBinning();

            //Open Maxim objects -- camera and application

            //Connect Maxim
            maximCam.LinkEnabled = BoolToSbyte(true);

            //Set binning
            maximCam.GuiderBinning = (sbyte)binning;
            short bin = maximCam.GuiderBinning;
            LogIt("Binning set to: " + bin.ToString());

            //Wait a couple of seconds for MDL to get connected
            Thread.Sleep(2000);
            if (AutoStarCheckBox.Checked)
            {
                LogIt("Locate: Setting AutoSelectStar On");
                maximCam.GuiderAutoSelectStar = BoolToSbyte(true);
            }
            else
            {
                LogIt("Locate: Setting AutoSelectStar Off -- using Locate");
                maximCam.GuiderAutoSelectStar = BoolToSbyte(false);
            }
            //Clear previous star position
            LogIt("Clearing previous guide star position");
            maximCam.GuiderSetStarPosition(0, 0);

            //Find Star automatically via guider exposure
            bool guiderStatus = SbyteToBool(maximCam.GuiderExpose(duration));
            while (SbyteToBool(maximCam.GuiderRunning))
            {
                LogIt(".", false);
                Thread.Sleep(1000);
            }

            if (guiderStatus)
            {
                GuideStarX.Text = maximCam.GuiderXStarPosition.ToString();
                GuideStarY.Text = maximCam.GuiderYStarPosition.ToString();
                LogIt("Exposure Passed");
            }
            else
            {
                LogIt("Exposure Failed");
                LogIt("Locate Star Test Failed");
                return;
            }
            if (maximCam.GuiderXStarPosition == 0 && maximCam.GuiderYStarPosition == 0)
            {
                LogIt("Guide Star Not Located -- 0,0 coordinate result");
                LogIt("Locate Star Test Failed");
            }
            else
            {
                LogIt("Guide Star Located at " + maximCam.GuiderXStarPosition.ToString() + " X / " + maximCam.GuiderYStarPosition.ToString() + " Y");
                LogIt("Locate Star Test Passed");
            }
            CalStatusBox.Text = ReadCalibrationStatus();
        }

        private void CalibrationTestButton_Click(object sender, EventArgs e)
        {
            LogIt("\r\n");
            LogIt("Testing Calibration");
            //
            //This routine automates a complete guider calibration in Maxim DL, i.e. guider and AO-X
            //

            GuiderDuration = (double)ExposureBox.Value; ; //Exposure length in seconds
            GuiderBinning = GetBinning();

            //Connect Maxim
            maximCam.LinkEnabled = BoolToSbyte(true);
            //Set binning
            maximCam.GuiderBinning = (sbyte)GuiderBinning;
            short bin = maximCam.GuiderBinning;
            LogIt("Binning set to: " + bin.ToString());

            //IF AutoStar is checked, then set MDL to find star automatically prior to calibration
            // otherwise find the star using the "Locate" function
            if (AutoStarCheckBox.Checked)
            {
                LogIt("Calibration: Setting AutoSelectStar On");
                maximCam.GuiderAutoSelectStar = BoolToSbyte(true);
            }
            else
            {
                LogIt("Calibration: Setting AutoSelectStar Off -- using Locate results");
                maximCam.GuiderAutoSelectStar = BoolToSbyte(false);
                //Find Star automatically via guider exposure
                //bool guiderStatus = SbyteToBool(maximCam.GuiderExpose(GuiderDuration));
                //while (SbyteToBool(maximCam.GuiderRunning))
                //{
                //    LogIt(".", false);
                //    Thread.Sleep(1000);
                //}

                //if (guiderStatus)
                //    LogIt("Calibration: Locate exposure Passed");
                //else
                //{
                //    LogIt("Calibration: Locate exposure Failed");
                //    LogIt("Calibration Test Failed");
                //    CalStatusBox.Text = ReadCalibrationStatus();
                //    return;
                //}

                LogIt("Calibration: Checking Guider Star Position");
                GuideStarX.Text = maximCam.GuiderXStarPosition.ToString();
                GuideStarY.Text = maximCam.GuiderYStarPosition.ToString();
                if (maximCam.GuiderXStarPosition == 0 && maximCam.GuiderYStarPosition == 0)
                {
                    LogIt("Calibration: Guide Star Position Failed with 0,0 coordinates");
                    LogIt("Calibration Test Failed");
                    CalStatusBox.Text = ReadCalibrationStatus();
                    return;
                }
                else
                    LogIt("Calibration: Guide Star Position Validated");
                CalStatusBox.Text = ReadCalibrationStatus();
            }

            bool calResult = false;
            //Start the guider calibration using the same exposure length
            try
            {
                calResult = SbyteToBool(maximCam.GuiderCalibrate(GuiderDuration));
            }
            catch (Exception ex)
            {
                LogIt("Calibration: Exception " + ex.Message);
                return;
            }
            if (DelayCheckBox.Checked)
            {
                Thread.Sleep(2000);
            }
            int calImmediateState = maximCam.GuiderCalState;

            while (maximCam.GuiderCalState == (int)CalibrationState.Calibrating)
                Thread.Sleep(1000);

            LogIt("Cal Start Result: " + calResult.ToString());
            if (calResult)
                LogIt("Cal start result = true");
            else
            {
                LogIt("Cal start result = false");
                LogIt("Calibration Test Failed");
                CalStatusBox.Text = ReadCalibrationStatus();
                return;
            }

            //Check to see if guidercalstate was set correctly immediately after starting cal
            if (calImmediateState != 1)
                LogIt("Error -- Immediate calstate reading is: " + GetCompletion(calImmediateState));
            else
                LogIt("Awaiting on Cal Complete  ");

            //Take another reading and Wait for calibration to complete
            while (maximCam.GuiderCalState == (int)CalibrationState.Calibrating)
            {
                LogIt(".", false);
                Thread.Sleep(1000);
            }
            LogIt("\r\n", false);
            //Report calibration result upon completion status, either 2 for successful or 3 for unsuccessful
            LogIt("Cal done with results: " + GetCompletion(maximCam.GuiderCalState) + " at binning " + maximCam.GuiderBinning.ToString());
            CalStatusBox.Text = ReadCalibrationStatus();
        }

        private void GuidingTestButton_Click(object sender, EventArgs e)
        {
            LogIt("\r\n");
            LogIt("Testing Guiding");
            //
            //This routine automates a complete guider calibration in Maxim DL, i.e. guider and AO-X
            //

            double duration = (double)ExposureBox.Value; ; //Exposure length in seconds
            int binning = GetBinning();

            //Open Maxim objects -- camera and application
            //Connect Maxim
            maximCam.LinkEnabled = BoolToSbyte(true);
            //Turn off guiding and exit if running
            if (SbyteToBool(maximCam.GuiderRunning))
            {
                maximCam.GuiderStop();
                LogIt("Guiding Stopped");
                GuidingTestButton.Text = "Guider Test";
                return;
            }
            //Set binning
            maximCam.GuiderBinning = (sbyte)binning;
            short bin = maximCam.GuiderBinning;
            LogIt("Binning set to: " + bin.ToString());

            //Start the guider calibration using the same exposure length
            bool gStart = SbyteToBool(maximCam.GuiderTrack(duration));
            bool gImmediateState = SbyteToBool(maximCam.GuiderRunning);
            //Check to see if guidercalstate has been set correctly immediately after starting cal
            if (!gImmediateState)
                LogIt("Error -- Immediate Guider reading is: " + gImmediateState);
            if (DelayCheckBox.Checked)
            {
                Thread.Sleep(2000);
            }
            bool gResult = SbyteToBool(maximCam.GuiderRunning);
            LogIt("Guider Start Result: " + gResult.ToString());
            if (gResult)
                LogIt("Guider start result = true");
            else
            {
                LogIt("Guider start result = false");
                LogIt("Guider Test Failed");
                return;
            }

            LogIt("Checking guide star location");
            GuideStarX.Text = maximCam.GuiderXStarPosition.ToString();
            GuideStarY.Text = maximCam.GuiderYStarPosition.ToString();

            LogIt("");
            //Report calibration result upon completion status, either 2 for successful or 3 for unsuccessful
            GuidingTestButton.Text = "Guider Stop";
            CalStatusBox.Text = ReadCalibrationStatus();
        }

        private void SaveLogsButton_Click(object sender, EventArgs e)
        {
            List<string> mdlLog = GetMDLLog();
            List<string> aoxLog = GetAOXLog();
            saveFileDialog1.Filter = "Log files (*.log)|*.log";
            DialogResult saveLogResult = saveFileDialog1.ShowDialog();
            if (saveLogResult != DialogResult.OK)
                return;
            //FileStream logStream = File.Open(saveFileDialog1.FileName, FileMode.OpenOrCreate);
            StreamWriter logStream = System.IO.File.CreateText(saveFileDialog1.FileName);
            //Copy local log into save file
            logStream.WriteLine("***************");
            logStream.WriteLine("MDL Guider Test Log");
            logStream.WriteLine("***************");
            foreach (string logLine in logList)
                logStream.WriteLine(logLine);
            //Copy MDL AO log file to it
            logStream.WriteLine("***************");
            logStream.WriteLine("MDL Log");
            logStream.WriteLine("***************");
            foreach (string logLIne in mdlLog)
                logStream.WriteLine(logLIne);
            logStream.WriteLine("***************");
            logStream.WriteLine("MDL Guider AO Log");
            logStream.WriteLine("***************");
            foreach (string logLIne in aoxLog)
                logStream.WriteLine(logLIne);
            logStream.Close();
        }

        private void LogIt(string text, bool newLine = true)
        {
            if (!newLine)
            {
                LogTextBox.AppendText(text);
            }
            else
            {
                string logTextLine = DateTime.Now.ToString("HH:MM:ss.ss") + "   " + text;
                logList.Add(logTextLine);
                LogTextBox.AppendText(logTextLine + "\r\n");
            }
        }

        private int GetBinning()
        {
            if (Binning1Button.Checked)
                return 1;
            if (Binning2Button.Checked)
                return 2;
            if (Binning3Button.Checked)
                return 3;
            if (Binning4Button.Checked)
                return 4;
            return 0;
        }

        private List<string> GetFilterNames()
        {
            List<string> filterNames = new List<string>();
            maximCam.LinkEnabled = BoolToSbyte(true);
            foreach (string f in maximCam.FilterNames)
                filterNames.Add(f);
            return filterNames;
        }

        private string GetCompletion(int calState)
        {
            switch (calState)
            {
                case 0:
                    return "Not Calibrated";
                case 1:
                    return "Calibrating";
                case 2:
                    return "Calibration Successful";
                case 3:
                    return "Calibration Failed";
                default:
                    return "Huh?";
            }
        }

        private List<string> GetAOXLog()
        {
            List<string> logList = new List<string>();

            string userDocumentDirectoryPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            string mdlLogFilePath = userDocumentDirectoryPath + "\\MaxIm DL 7\\Settings\\Log";
            string mdlAOXLogFilePath = mdlLogFilePath + "\\DLImagingAO";
            string currentDateLogPath = mdlAOXLogFilePath + "\\" + DateTime.Now.ToString("yyyyMMdd") + ".log";

            //Try to open today's log, return null list if failed
            StreamReader textStream;
            try { textStream = new StreamReader(currentDateLogPath); }
            catch { return logList; }

            //Read log into list
            while (textStream.Peek() != -1)
                logList.Add(textStream.ReadLine());
            textStream.Close();
            return logList;
        }

        private List<string> GetMDLLog()
        {
            List<string> logList = new List<string>();

            string userDocumentDirectoryPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            string mdlLogFilePath = userDocumentDirectoryPath + "\\MaxIm DL 7\\Settings\\Log";
            string currentDateLogPath = mdlLogFilePath + "\\" + DateTime.Now.ToString("yyyyMMdd") + ".log";

            //Try to open today's log, return null list if failed
            StreamReader textStream;
            try { textStream = new StreamReader(currentDateLogPath); }
            catch { return logList; }

            //Read log into list
            while (textStream.Peek() != -1)
                logList.Add(textStream.ReadLine());
            textStream.Close();
            return logList;
        }

        private bool SbyteToBool(sbyte value)
        {
            if (value == 0)
                return false;
            else
                return true;
        }

        private sbyte BoolToSbyte(bool value)
        {
            if (value)
                return 1;
            else
                return 0;
        }

        private void FilterListBox_SelectedIndexChanged(object sender, EventArgs e)
        {
            //set main camera filter
            MainFilterNumber = FilterListBox.SelectedIndex;
        }

        private void MoveStarTestButton_Click(object sender, EventArgs e)
        {
            LogIt("\r\n");
            LogIt("Guider Move Start Location Test");
            //Connect Maxim
            maximCam.LinkEnabled = BoolToSbyte(true);
            //Get current star position
            LogIt("Moving Guider Star location to X=" + (maximCam.GuiderXStarPosition + (float)DeltaXBox.Value).ToString("0.00") +
                               " / Y = " + (maximCam.GuiderYStarPosition + (float)DeltaYBox.Value).ToString("0.00"));
            sbyte moveResult = BoolToSbyte(false);
            try
            {
                moveResult = maximCam.GuiderMoveStar(maximCam.GuiderXStarPosition + (float)DeltaXBox.Value,
                                                    maximCam.GuiderYStarPosition + (float)DeltaYBox.Value);
            }
            catch (Exception ex)
            {
                LogIt("Move failed: " + ex.Message);
                moveResult = BoolToSbyte(false);
            }
            if (SbyteToBool(moveResult))
                LogIt("Move Star successful");
            else
                LogIt("Move Star failed");

            LogIt("Updating Guider Star Position");
            GuideStarX.Text = maximCam.GuiderXStarPosition.ToString();
            GuideStarY.Text = maximCam.GuiderYStarPosition.ToString();
            return;
        }

        private void MainCameraExposureButton_Click(object sender, EventArgs e)
        {
            LogIt("\r\n");
            LogIt("Main Camera Exposure");
            //
            //This routine automates a camera exposure in Maxim DL, i.e. guider and AO-X
            //

            double duration = (double)MainCameraExposureBox.Value; ; //Exposure length in seconds
            int cameraBinning = GetBinning();


            //Open Maxim objects -- camera and application
            //Connect Maxim
            maximCam.LinkEnabled = BoolToSbyte(true);
            //Set binning
            maximCam.BinX = (sbyte)cameraBinning;
            maximCam.BinY = (sbyte)cameraBinning;
            LogIt("Main Camera Binning set to: " + maximCam.BinX.ToString() + " / " + maximCam.BinY.ToString());
            //filter
            maximCam.Filter = (short)MainFilterNumber;
            LogIt("Main Camera Filter set to: " + maximCam.Filter.ToString());
            //Expose
            bool cameraStatus = SbyteToBool(maximCam.Expose(duration, 1));
            if (cameraStatus)
                LogIt("Camera Exposure Started for " + duration.ToString() + " seconds");
            else
            {
                LogIt("Camera Exposure Failed");
                LogIt("Camera Exposusre Test Failed");
                return;
            }

            //Get guide star position
            LogIt("Updating Guider Star Position");
            GuideStarX.Text = maximCam.GuiderXStarPosition.ToString();
            GuideStarY.Text = maximCam.GuiderYStarPosition.ToString();

            //Take another reading and Wait for calibration to complete

            while (!SbyteToBool(maximCam.ImageReady))
            {
                LogIt("Camera Status = " + maximCam.CameraStatus.ToString());
                Thread.Sleep(1000);
            }
            //Report exposure result upon completion status, either 2 for successful or 3 for unsuccessful
            LogIt("Main camera exposure done with results: " + maximCam.CameraStatus.ToString());
        }

        private void FilterLabelBox_Click(object sender, EventArgs e)
        {
            //Read in filter names
            List<string> filterNames = GetFilterNames();
            FilterListBox.Items.Clear();
            foreach (string filterName in filterNames)
                FilterListBox.Items.Add(filterName);
        }

        private string ReadCalibrationStatus()
        {
            //Retrieves the current state of guider calibration.The returned value will be one of the following:
            //0 - Since MaxIm was launched, the guider has not been calibrated
            //1 - MaxIm is currently calibrating the guider.
            //2 - The last attempt to calibrate the guider completed successfully.
            //3 - The last attempt to calibrate the guider failed.

            int calState = -1;
            try
            {
                calState = maximCam.GuiderCalState;
            }
            catch (Exception ex)
            {
                LogIt("Read GuiderCalState Exception Thrown: " + ex.Message, true);
                //return "Ex";
            }
            switch (calState)
            {
                case 0: return "Not Calibrated";
                case 1: return "Calibrating";
                case 2: return "Calibrated";
                case 3: return "Calibration Failed";
                default: return "?";
            }
        }

        private void GuideStatusButton_Click(object sender, EventArgs e)
        {
            ReadCalibrationStatus();
        }

        private void OnTopCheckBox_CheckedChanged(object sender, EventArgs e)
        {
            this.TopMost = OnTopCheckBox.Checked;
        }

        private void CloseButton_Click(object sender, EventArgs e)
        {
            ConnectButton_Click(sender, e);
            maximApp = null;
            maximCam = null;
            Dispose();
            Close();
        }

        public static string SelfVersion
        {
            get
            {
                return Environment.GetEnvironmentVariable("ClickOnce_CurrentVersion");
            }
        }
    }
}

