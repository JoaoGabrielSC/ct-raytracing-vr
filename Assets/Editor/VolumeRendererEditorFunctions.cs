using UnityEditor;
using UnityEngine;
using System.Collections.Generic;
using System.Threading.Tasks;
using WebSocketSharp;
using Newtonsoft.Json;
using System.IO;
using System;
using System.Linq;

namespace UnityVolumeRendering
{
    public class VolumeRendererEditorFunctions
    {
        private static WebSocket websocket;
        public static string tempFolderPath = Path.Combine(Application.dataPath, "temp");
        public static string wsUrl = "ws://127.0.0.1:8000/ws";
        private static List<WebSocketResponse> dicomImages = new List<WebSocketResponse>();

        [MenuItem("Volume Rendering/Load dataset/Load DICOM via WebSocket")]
        private static async void LoadDICOMViaWebSocket()
        {
            string patientId = "CQ500-CT-455";

            websocket = new WebSocket(wsUrl);

            websocket.OnOpen += (sender, e) =>
            {
                Debug.Log("WebSocket connection opened.");
                var message = new { action = "GET_DATASET", patient_id = patientId };
                string jsonMessage = JsonConvert.SerializeObject(message);
                websocket.Send(jsonMessage);
            };

            websocket.OnMessage += (sender, e) =>
            {
                Debug.Log("📩 Mensagem recebida:");
                HandleWebSocketMessage(e);

            };

            websocket.OnError += (sender, e) =>
            {
                Debug.LogError("WebSocket Error: " + e.Message);
            };

            websocket.OnClose += (sender, e) =>
            {
                Debug.Log("WebSocket connection closed with code: " + e.Code + " and reason " + e.Reason);
            };

            await Task.Run(() => websocket.Connect());
        }

        private static void HandleWebSocketMessage(MessageEventArgs e)
        {
            if (e.IsBinary) // Verifica se a mensagem é binária
            {
                Debug.Log("Recebendo dados binários do DICOM" + e);

                // Salva o arquivo localmente
                SaveDicomFileLocally(e.RawData);

            }
            else if (e.IsText)
            {
                try
                {
                    var response = JsonConvert.DeserializeObject<WebSocketResponse>(e.Data);

                    if (response.status == "LOAD")
                    {
                        ShowDICOMLoaded(tempFolderPath);
                    }

                    if (response.status == "DATASET")
                    {
                        dicomImages.Add(response);
                        Debug.Log($"📡 DICOM recebido: {response.file_name}");

                        EditorApplication.delayCall += () => ProcessDICOMImages();
                    }
                    else if (response.status == "NO_DATA")
                    {
                        Debug.LogError("❌ Nenhum dado encontrado para o paciente.");
                    }
                    else if (response.status == "ERROR")
                    {
                        Debug.LogError("⚠️ Erro ao buscar DICOM: " + response.message);
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogError($"❌ Erro ao processar a mensagem WebSocket: {ex.Message}");
                }
            }
        }

        private static void SaveDicomFileLocally(byte[] dicomData)
        {
            EditorApplication.delayCall += () =>
            {
                try
                {
                    string tempFolderPath = Path.Combine(Application.dataPath, "temp");
                    if (!Directory.Exists(tempFolderPath))
                    {
                        Directory.CreateDirectory(tempFolderPath);
                    }

                    string uniqueFileName = $"dicom_{DateTime.Now:yyyyMMdd_HHmmss}_{Guid.NewGuid()}.dcm";
                    string filePath = Path.Combine(tempFolderPath, uniqueFileName);
                    File.WriteAllBytes(filePath, dicomData);

                    Debug.Log($"✅ Arquivo salvo com sucesso em: {filePath}");
                }
                catch (Exception ex)
                {
                    Debug.LogError($"❌ Erro ao salvar o arquivo: {ex.Message}");
                }
            };
        }

        [MenuItem("Volume Rendering/Load dataset/Load raw dataset")]
        static void ShowDatasetImporter()
        {
            string file = EditorUtility.OpenFilePanel("Select a dataset to load", "DataFiles", "");
            if (File.Exists(file))
            {
                RAWDatasetImporterEditorWindow wnd = (RAWDatasetImporterEditorWindow)EditorWindow.GetWindow(typeof(RAWDatasetImporterEditorWindow));
                if (wnd != null)
                    wnd.Close();

                wnd = new RAWDatasetImporterEditorWindow(file);
                wnd.Show();
            }
            else
            {
                Debug.LogError("File doesn't exist: " + file);
            }
        }

        [MenuItem("Volume Rendering/Process DICOM Images")]
        private static async void ProcessDICOMImages()
        {
            if (dicomImages.Count == 0)
            {
                Debug.LogError("❌ Nenhuma imagem DICOM armazenada para processar.");
                return;
            }

            Debug.Log("📥 Iniciando processamento das imagens DICOM armazenadas...");

            foreach (var dicom in dicomImages)
            {
                await ProcessDICOMDataAsync(new List<string> { dicom.data });
            }

            Debug.Log("✅ Todas as imagens DICOM foram processadas.");
        }


        [MenuItem("Volume Rendering/Load dataset/Load DICOM")]
        static void ShowDICOMImporter()
        {
            EditorApplication.delayCall += () =>
            {
                string dir = EditorUtility.OpenFolderPanel("Select a folder to load", "", "");
                if (Directory.Exists(dir))
                {
                    bool recursive = true;

                    IEnumerable<string> fileCandidates = Directory.EnumerateFiles(dir, "*.*", recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly)
                        .Where(p => p.EndsWith(".dcm", StringComparison.InvariantCultureIgnoreCase) || p.EndsWith(".dicom", StringComparison.InvariantCultureIgnoreCase) || p.EndsWith(".dicm", StringComparison.InvariantCultureIgnoreCase));

                    if (!fileCandidates.Any())
                    {
#if UNITY_EDITOR
                        if (UnityEditor.EditorUtility.DisplayDialog("Could not find any DICOM files",
                            $"Failed to find any files with DICOM file extension.{Environment.NewLine}Do you want to include files without DICOM file extension?", "Yes", "No"))
                        {
                            fileCandidates = Directory.EnumerateFiles(dir, "*.*", recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly);
                        }
#endif
                    }

                    if (fileCandidates.Any())
                    {

                        Debug.Log("Enviando dataset via websocket");
                        Debug.Log("Websocket:" + wsUrl);
                        websocket = new WebSocket(wsUrl);
                        websocket.OnOpen += (sender, e) =>
                        {
                            Debug.Log("WebSocket connection opened.");

                            foreach (string dicomFilePath in fileCandidates)
                            {
                                Debug.Log("Enviando dicom para o servidor");
                                byte[] dicomBytes = File.ReadAllBytes(dicomFilePath);

                                var sendDataMessage = new
                                {
                                    action = "SEND_DATA",
                                    status = "SEND_DATA",
                                    file_name = Path.GetFileName(dicomFilePath),
                                    data = Convert.ToBase64String(dicomBytes)
                                };

                                string jsonMessage = JsonConvert.SerializeObject(sendDataMessage);
                                websocket.Send(jsonMessage);
                                Debug.Log($"📤 Enviado DICOM {Path.GetFileName(dicomFilePath)} via WebSocket.");
                            }
                        };

                        websocket.OnError += (sender, e) =>
                        {
                            Debug.LogError("WebSocket Error: " + e.Message);
                        };

                        websocket.OnClose += (sender, e) =>
                        {
                            Debug.Log("WebSocket connection closed.");
                        };
                        websocket.Connect();

                        IImageSequenceImporter importer = ImporterFactory.CreateImageSequenceImporter(ImageSequenceFormat.DICOM);
                        IEnumerable<IImageSequenceSeries> seriesList = importer.LoadSeries(fileCandidates);
                        float numVolumesCreated = 0;

                        foreach (IImageSequenceSeries series in seriesList)
                        {
                            VolumeDataset dataset = importer.ImportSeries(series);
                            if (dataset != null)
                            {
                                if (EditorPrefs.GetBool("DownscaleDatasetPrompt"))
                                {
                                    if (EditorUtility.DisplayDialog("Optional DownScaling",
                                        $"Do you want to downscale the dataset? The dataset's dimension is: {dataset.dimX} x {dataset.dimY} x {dataset.dimZ}", "Yes", "No"))
                                    {
                                        dataset.DownScaleData();
                                    }
                                }

                                VolumeRenderedObject obj = VolumeObjectFactory.CreateObject(dataset);
                                obj.transform.position = new Vector3(numVolumesCreated, 0, 0);
                                numVolumesCreated++;
                            }
                        }
                    }
                    else
                        Debug.LogError("Could not find any DICOM files to import.");
                }
                else
                {
                    Debug.LogError("Directory doesn't exist: " + dir);
                }
            };
        }

        static void ShowDICOMLoaded(string dir)
        {
            EditorApplication.delayCall += () =>
            {
                if (Directory.Exists(dir))
                {
                    bool recursive = true;

                    IEnumerable<string> fileCandidates = Directory.EnumerateFiles(dir, "*.*", recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly)
                        .Where(p => p.EndsWith(".dcm", StringComparison.InvariantCultureIgnoreCase) || p.EndsWith(".dicom", StringComparison.InvariantCultureIgnoreCase) || p.EndsWith(".dicm", StringComparison.InvariantCultureIgnoreCase));

                    if (!fileCandidates.Any())
                    {
#if UNITY_EDITOR
                        if (UnityEditor.EditorUtility.DisplayDialog("Could not find any DICOM files",
                            $"Failed to find any files with DICOM file extension.{Environment.NewLine}Do you want to include files without DICOM file extension?", "Yes", "No"))
                        {
                            fileCandidates = Directory.EnumerateFiles(dir, "*.*", recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly);
                        }
#endif
                    }

                    if (fileCandidates.Any())
                    {

                        Debug.Log("Enviando dataset via websocket");
                        string dicomFilePath = fileCandidates.First();

                        byte[] dicomBytes = File.ReadAllBytes(dicomFilePath);

                        var sendDataMessage = new
                        {
                            action = "SEND_DATA",
                            status = "SEND_DATA",
                            file_name = Path.GetFileName(dicomFilePath),
                            data = Convert.ToBase64String(dicomBytes)


                        };

                        websocket.OnOpen += (sender, e) =>
                        {
                            Debug.Log("WebSocket connection opened.");
                            string jsonMessage = JsonConvert.SerializeObject(sendDataMessage);
                            websocket.Send(jsonMessage);
                        };

                        IImageSequenceImporter importer = ImporterFactory.CreateImageSequenceImporter(ImageSequenceFormat.DICOM);
                        IEnumerable<IImageSequenceSeries> seriesList = importer.LoadSeries(fileCandidates);
                        float numVolumesCreated = 0;

                        foreach (IImageSequenceSeries series in seriesList)
                        {
                            VolumeDataset dataset = importer.ImportSeries(series);
                            if (dataset != null)
                            {
                                if (EditorPrefs.GetBool("DownscaleDatasetPrompt"))
                                {
                                    if (EditorUtility.DisplayDialog("Optional DownScaling",
                                        $"Do you want to downscale the dataset? The dataset's dimension is: {dataset.dimX} x {dataset.dimY} x {dataset.dimZ}", "Yes", "No"))
                                    {
                                        dataset.DownScaleData();
                                    }
                                }

                                VolumeRenderedObject obj = VolumeObjectFactory.CreateObject(dataset);
                                obj.transform.position = new Vector3(numVolumesCreated, 0, 0);
                                numVolumesCreated++;
                            }
                        }
                    }
                    else
                        Debug.LogError("Could not find any DICOM files to import.");
                }
                else
                {
                    Debug.LogError("Directory doesn't exist: " + dir);
                }
            };
        }

        private static async Task ProcessDICOMDataAsync(List<string> base64Images)
        {
            Debug.Log($"📥 Processando {base64Images.Count} imagens DICOM");

            try
            {
                List<string> tempFilePaths = new List<string>();

                foreach (string base64Data in base64Images)
                {
                    byte[] dicomBytes = Convert.FromBase64String(base64Data);
                    string tempFilePath = Path.Combine(Application.temporaryCachePath, Guid.NewGuid().ToString() + ".dcm");

                    File.WriteAllBytes(tempFilePath, dicomBytes);
                    tempFilePaths.Add(tempFilePath);
                }

                using (ProgressHandler progressHandler = new ProgressHandler(new EditorProgressView()))
                {
                    progressHandler.StartStage(0.5f, "Importando dataset");

                    IImageSequenceImporter importer = ImporterFactory.CreateImageSequenceImporter(ImageSequenceFormat.DICOM);

                    IEnumerable<IImageSequenceSeries> seriesList = await importer.LoadSeriesAsync(tempFilePaths, new ImageSequenceImportSettings { progressHandler = progressHandler });

                    progressHandler.EndStage();
                    progressHandler.StartStage(0.5f, "Criando objeto 3D");

                    foreach (IImageSequenceSeries series in seriesList)
                    {
                        VolumeDataset dataset = await importer.ImportSeriesAsync(series, new ImageSequenceImportSettings { progressHandler = progressHandler });
                        if (dataset != null)
                        {
                            VolumeRenderedObject obj = await VolumeObjectFactory.CreateObjectAsync(dataset);
                            obj.transform.position = Vector3.zero;
                        }
                    }

                    progressHandler.EndStage();
                    Debug.Log("✅ DICOM processado e renderizado.");
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"❌ Erro ao processar DICOM: {e.Message}");
            }
        }

        [MenuItem("Volume Rendering/Load dataset/Load NRRD dataset")]
        static void ShowNRRDDatasetImporter()
        {
            if (!SimpleITKManager.IsSITKEnabled())
            {
                if (EditorUtility.DisplayDialog("Missing SimpleITK", "You need to download SimpleITK to load NRRD datasets from the import settings menu.\n" +
                    "Do you want to open the import settings menu?", "Yes", "No"))
                {
                    ImportSettingsEditorWindow.ShowWindow();
                }
                return;
            }

            string file = EditorUtility.OpenFilePanel("Select a dataset to load (.nrrd)", "DataFiles", "");
            if (File.Exists(file))
            {
                IImageFileImporter importer = ImporterFactory.CreateImageFileImporter(ImageFileFormat.NRRD);
                VolumeDataset dataset = importer.Import(file);

                if (dataset != null)
                {
                    VolumeRenderedObject obj = VolumeObjectFactory.CreateObject(dataset);
                }
                else
                {
                    Debug.LogError("Failed to import datset");
                }
            }
            else
            {
                Debug.LogError("File doesn't exist: " + file);
            }
        }

        [MenuItem("Volume Rendering/Load dataset/Load NIFTI dataset")]
        static void ShowNIFTIDatasetImporter()
        {
            if (!SimpleITKManager.IsSITKEnabled())
            {
                if (EditorUtility.DisplayDialog("Missing SimpleITK", "You need to download SimpleITK to load NRRD datasets from the import settings menu.\n" +
                    "Do you want to open the import settings menu?", "Yes", "No"))
                {
                    ImportSettingsEditorWindow.ShowWindow();
                }
                return;
            }

            string file = EditorUtility.OpenFilePanel("Select a dataset to load (.nii)", "DataFiles", "");
            if (File.Exists(file))
            {
                IImageFileImporter importer = ImporterFactory.CreateImageFileImporter(ImageFileFormat.NIFTI);
                VolumeDataset dataset = importer.Import(file);

                if (dataset != null)
                {
                    VolumeRenderedObject obj = VolumeObjectFactory.CreateObject(dataset);
                }
                else
                {
                    Debug.LogError("Failed to import datset");
                }
            }
            else
            {
                Debug.LogError("File doesn't exist: " + file);
            }
        }

        [MenuItem("Volume Rendering/Load dataset/Load PARCHG dataset")]
        static void ShowParDatasetImporter()
        {
            string file = EditorUtility.OpenFilePanel("Select a dataset to load", "DataFiles", "");
            if (File.Exists(file))
            {
                IImageFileImporter importer = ImporterFactory.CreateImageFileImporter(ImageFileFormat.VASP);
                VolumeDataset dataset = importer.Import(file);

                if (dataset != null)
                {
                    VolumeRenderedObject obj = VolumeObjectFactory.CreateObject(dataset);
                }
                else
                {
                    Debug.LogError("Failed to import datset");
                }
            }
            else
            {
                Debug.LogError("File doesn't exist: " + file);
            }
        }

        [MenuItem("Volume Rendering/Load dataset/Load image sequence")]
        static void ShowSequenceImporter()
        {
            string dir = EditorUtility.OpenFolderPanel("Select a folder to load", "", "");

            if (Directory.Exists(dir))
            {
                List<string> filePaths = Directory.GetFiles(dir).ToList();
                IImageSequenceImporter importer = ImporterFactory.CreateImageSequenceImporter(ImageSequenceFormat.ImageSequence);

                IEnumerable<IImageSequenceSeries> seriesList = importer.LoadSeries(filePaths);

                foreach (IImageSequenceSeries series in seriesList)
                {
                    VolumeDataset dataset = importer.ImportSeries(series);
                    if (dataset != null)
                    {
                        if (EditorPrefs.GetBool("DownscaleDatasetPrompt"))
                        {
                            if (EditorUtility.DisplayDialog("Optional DownScaling",
                                $"Do you want to downscale the dataset? The dataset's dimension is: {dataset.dimX} x {dataset.dimY} x {dataset.dimZ}", "Yes", "No"))
                            {
                                dataset.DownScaleData();
                            }
                        }
                        VolumeObjectFactory.CreateObject(dataset);
                    }
                }
            }
            else
            {
                Debug.LogError("Directory doesn't exist: " + dir);
            }
        }

        [MenuItem("Volume Rendering/Cross section/Cross section plane")]
        static void OnMenuItemClick()
        {
            VolumeRenderedObject[] objects = GameObject.FindObjectsOfType<VolumeRenderedObject>();
            if (objects.Length == 1)
                VolumeObjectFactory.SpawnCrossSectionPlane(objects[0]);
            else
            {
                CrossSectionPlaneEditorWindow wnd = new CrossSectionPlaneEditorWindow();
                wnd.Show();
            }
        }

        [MenuItem("Volume Rendering/Cross section/Box cutout")]
        static void SpawnCutoutBox()
        {
            VolumeRenderedObject[] objects = GameObject.FindObjectsOfType<VolumeRenderedObject>();
            if (objects.Length == 1)
                VolumeObjectFactory.SpawnCutoutBox(objects[0]);
        }

        [MenuItem("Volume Rendering/1D Transfer Function")]
        public static void Show1DTFWindow()
        {
            VolumeRenderedObject volRendObj = SelectionHelper.GetSelectedVolumeObject();
            if (volRendObj != null)
            {
                volRendObj.SetTransferFunctionMode(TFRenderMode.TF1D);
                TransferFunctionEditorWindow.ShowWindow(volRendObj);
            }
            else
            {
                EditorUtility.DisplayDialog("No imported dataset", "You need to import a dataset first", "Ok");
            }
        }

        [MenuItem("Volume Rendering/2D Transfer Function")]
        public static void Show2DTFWindow()
        {
            TransferFunction2DEditorWindow.ShowWindow();
        }

        [MenuItem("Volume Rendering/Slice renderer")]
        static void ShowSliceRenderer()
        {
            SliceRenderingEditorWindow.ShowWindow();
        }

        [MenuItem("Volume Rendering/Value range")]
        static void ShowValueRangeWindow()
        {
            ValueRangeEditorWindow.ShowWindow();
        }

        [MenuItem("Volume Rendering/Settigs")]
        static void ShowSettingsWindow()
        {
            ImportSettingsEditorWindow.ShowWindow();
        }


        [Serializable]
        public class WebSocketResponse
        {
            public string status;
            public string file_name;
            public string data;
            public string message;
        }
    }
}
