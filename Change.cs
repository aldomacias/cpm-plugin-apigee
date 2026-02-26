using System.Collections.Generic;
using CyberArk.Extensions.Plugins.Models;
using CyberArk.Extensions.Utilties.Logger;
using CyberArk.Extensions.Utilties.Reader;
using System;
using System.IO;
using System.Threading.Tasks;

using Console = System.Diagnostics.Debug;
using Google.Apis.Auth.OAuth2;
using System.Net;
using System.Linq;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Text;
using CyberArk.Extensions.Infra.Common;
using CyberArk.Extensions.Utilties;

// Change the Template name space
namespace CyberArk.Extensions.Plugin.Apigee
{
    public class Change : BaseAction
    {
        #region Consts
        

        
        public static readonly string USERNAME = "username";
        public static readonly string EMAIL = "email";
        public static readonly string ORGANIZATION = "organization";
        public static readonly string KEYEXPIRESIN = "keyexpiresin";

        #endregion

        #region constructor
        /// <summary>
        /// Logon Ctor. Do not change anything unless you would like to initialize local class members
        /// The Ctor passes the logger module and the plug-in account's parameters to base.
        /// Do not change Ctor's definition not create another.
        /// <param name="accountList"></param>
        /// <param name="logger"></param>
        public Change(List<IAccount> accountList, ILogger logger)
            : base(accountList, logger)
        {
        }
        #endregion

        #region Setter
        /// <summary>
        /// Defines the Action name that the class is implementing - Change
        /// </summary>
        override public CPMAction ActionName
        {
            get { return CPMAction.changepass; }
        }
        #endregion

        /// <summary>
        /// Plug-in Starting point function.
        /// </summary>
        /// <param name="platformOutput"></param>
        override public int run(ref PlatformOutput platformOutput)
        {
            Logger.MethodStart();
            Logger.WriteLine("Plugin - Inicializado");
            #region Init

            int RC = 9999;

            #endregion 

            try
            {

                #region Fetch Account Properties (FileCategories)

                // Example: Fetch mandatory parameter - Username.
                // A mandatory parameter is a parameter that must be defined in the account.
                // TargetAccount.AccountProp is a dictionary that provides access to all the file categories of the target account.
                // An exception will be thrown if the parameter does not exist in the account.
                string appName = ParametersAPI.GetMandatoryParameter(USERNAME, TargetAccount.AccountProp);
                string developerEmail = ParametersAPI.GetMandatoryParameter(EMAIL, TargetAccount.AccountProp);
                string orgName = ParametersAPI.GetMandatoryParameter(ORGANIZATION, TargetAccount.AccountProp);
                string newKeyExpirationInMilisec = ParametersAPI.GetMandatoryParameter(KEYEXPIRESIN, TargetAccount.AccountProp);

                // Example: Fetch optional parmetere - Port.
                // An optional parameter is a parameter that can be defined in the account or in the platform.
                // TargetAccount.ExtraInfoProp is a dictionary that provieds access to all the platform parameters of the target account.
                // An exception will be thrown if the parameter does not exist in neither the account or the platform.
                //string strPort = ParametersAPI.GetOptionalParameter(PORT, TargetAccount.AccountProp, TargetAccount.ExtraInfoProp);

                // Note: To fetch Logon, Reconcile, Master or Usage account properties,
                // replace the TargetAccount object with the relevant account's object.

                #endregion

                #region Fetch Account's Passwords
                Logger.WriteLine("Plugin - Fetching account's password");
                // Example : Fetch the target account's password.
                string targetAccountPassword = TargetAccount.CurrentPassword.convertSecureStringToString();
                Logger.WriteLine("Plugin - Fetching Logon account's password");
                string logonAccountPassword = LogOnAccount.CurrentPassword.convertSecureStringToString();

                // Example : Fetch the target account's new password.
                //string targetAccountNewPassword = TargetAccount.NewPassword.convertSecureStringToString();
                //string serviceAccountFilePath = "C:\\Users\\john\\source\\repos\\Apigee-rotacion\\Apigee-rotacion\\service_account.json";


                #endregion

                #region Logic
                /////////////// Put your code here ////////////////////////////
                // Logic goes here!!

                // Get Access Token from Google using json file in password field
                Logger.WriteLine("Plugin - Getting Access Token from GCP");
                var accessTokenTask = GetAccessTokenAsync(logonAccountPassword);
                accessTokenTask.Wait();
                string accessToken = accessTokenTask.Result;
                Logger.WriteLine($"Access Token: {accessToken}");

                // Get Application information to retrieve apiproducts and then create new api with same products
                var httpWebRequest = (HttpWebRequest)WebRequest.Create($"https://apigee.googleapis.com/v1/organizations/{orgName}/developers/{developerEmail}/apps/{appName}");

                httpWebRequest.ContentType = "application/json";
                httpWebRequest.Method = "GET";
                httpWebRequest.PreAuthenticate = true;
                httpWebRequest.Headers.Add("Authorization", "Bearer " + accessToken);
                var httpResponse = (HttpWebResponse)httpWebRequest.GetResponse();
                if (httpResponse.StatusCode != HttpStatusCode.OK)
                {
                    Logger.WriteLine($"Failed to get App Info: {httpResponse.StatusCode} - {httpResponse.GetResponseStream()}");
                    platformOutput.Message = $"Failed to get App Info: {httpResponse.StatusCode} - {httpResponse.GetResponseStream()}";
                    return 8010;
                }
                var result = "";
                using (var streamReader = new StreamReader(httpResponse.GetResponseStream()))
                {
                    result = streamReader.ReadToEnd();
                    Logger.WriteLine($"AppInfo: " + result);
                }

                var appInfo = Newtonsoft.Json.Linq.JObject.Parse(result);
                //Get apiproducts and create list to send when creating the new api
                string currentApiProducts = appInfo["credentials"][0]["apiProducts"].ToString(); //current apiProducts
                JArray apiProductsArray = (JArray)appInfo["credentials"][0]["apiProducts"];
                List<string> apiproductsList = new List<string>();
                Logger.WriteLine("Api Products Full: " + currentApiProducts);

                foreach (var product in apiProductsArray)
                {
                    string apiproductValue = product["apiproduct"].ToString();
                    apiproductsList.Add(apiproductValue);
                }
                Logger.WriteLine("Api Products List: " + apiproductsList);
                // Create new API Key
                httpWebRequest = (HttpWebRequest)WebRequest.Create($"https://apigee.googleapis.com/v1/organizations/{orgName}/developers/{developerEmail}/apps/{appName}");
                httpWebRequest.ContentType = "application/json";
                httpWebRequest.Method = "POST";
                httpWebRequest.PreAuthenticate = true;
                httpWebRequest.Headers.Add("Authorization", "Bearer " + accessToken);

                using (var streamWriter = new StreamWriter(httpWebRequest.GetRequestStream()))
                {
                    var payload = new
                    {
                        apiProducts = apiproductsList,
                        keyExpiresIn = newKeyExpirationInMilisec
                    };
                    string payloadJson = Newtonsoft.Json.JsonConvert.SerializeObject(payload);
                    Logger.WriteLine("JsonPost: " + payloadJson);
                    streamWriter.Write(payloadJson);
                }

                httpResponse = (HttpWebResponse)httpWebRequest.GetResponse();
                if (httpResponse.StatusCode != HttpStatusCode.OK)
                {
                    Logger.WriteLine($"Failed to create new API Key: {httpResponse.StatusCode} - {httpResponse.GetResponseStream()}");
                    platformOutput.Message = $"Failed to create new API Key: {httpResponse.StatusCode} - {httpResponse.GetResponseStream()}";
                    return 8010;
                }
                using (var streamReader = new StreamReader(httpResponse.GetResponseStream()))
                {
                    result = streamReader.ReadToEnd();
                    Logger.WriteLine($"New Api Key: " + result);
                }
                var newAppInfo = Newtonsoft.Json.Linq.JObject.Parse(result);
                //Get previous consumer keys to get the current api keys and identify the new one later
                string currentApiKeys = appInfo["credentials"].ToString(); //current consumer Keys
                JArray apiKeysArray = (JArray)appInfo["credentials"];
                List<Tuple<string, string>> apiKeysList = new List<Tuple<string, string>>();
                Logger.WriteLine("Api Keys Full: " + currentApiKeys);
                //preparing current consumer Keys for comparision
                foreach (var key in apiKeysArray)
                {
                    string apiKeytValue = key["consumerKey"].ToString();
                    string apiKeytSecret = key["consumerSecret"].ToString();
                    apiKeysList.Add(new Tuple<string, string>(apiKeytValue, apiKeytSecret));
                }
                Logger.WriteLine("Current Api Keys List: ");
                foreach (var key in apiKeysList) { Logger.WriteLine($"Key {key.Item1} - Secret {key.Item2}"); }

                //Get new consumer keys to identify the new one later
                string newApiKeys = newAppInfo["credentials"].ToString(); //current apiProducts
                JArray newApiKeysArray = (JArray)newAppInfo["credentials"];
                List<Tuple<string, string>> newApiKeysList = new List<Tuple<string, string>>();
                Logger.WriteLine("New Api Keys Full: " + newApiKeys);
                //preparing new consumer keys for comparision
                foreach (var key in newApiKeysArray)
                {
                    string apiKeytValue = key["consumerKey"].ToString();
                    string apiKeytSecret = key["consumerSecret"].ToString();
                    newApiKeysList.Add(new Tuple<string, string> (apiKeytValue,apiKeytSecret));
                }
                Logger.WriteLine("New Api Keys List: ");
                foreach(var key in newApiKeysList) { Logger.WriteLine($"Key {key.Item1} - Secret {key.Item2}"); }
                //compare old apikeys and new apikeys to extract the new one
                var newApiKey = newApiKeysList.Except(apiKeysList).FirstOrDefault();
                //convert to list to extract values and convert to json
                List<string> newApiKeyList = new List<string>();
                newApiKeyList.Add(newApiKey.Item1); //consumerKey
                newApiKeyList.Add(newApiKey.Item2); //consumerSecret
                string jsonNewKey = JsonConvert.SerializeObject(newApiKeyList); // consumerKey + consumerSecret in JSON format
                Logger.WriteLine($"The new Api Key JSON: {jsonNewKey}");

                //Encrypt to return to CPM
                CASOSEncryptor encryptor = new CASOSEncryptor();
                //String encrypedKey = encryptor.Encrypt(jsonNewKey);

                // Encrypt the values and store in a list.

                List<string> encryptedDataList = new List<string>();
                encryptedDataList.Add(encryptor.Encrypt(newApiKey.Item1));
                encryptedDataList.Add(encryptor.Encrypt(newApiKey.Item2));

                // Write the list to a file.

                CPMEncryptedFileWriter cpmEncryptedFileWriter = new CPMEncryptedFileWriter();
                cpmEncryptedFileWriter.Write(encryptedDataList);

                RC = 0;
                /////////////// Put your code here ////////////////////////////
                ///
                #endregion Logic
            }
            catch (Exception ex)
            {
                switch (ex.Message)
                {
                    case string s when ex.Message.Contains("401 (Unauthorized)"):
                        RC = 8401;
                        platformOutput.Message = ex.Message + " Possible cause: Invalid service account token";
                        break;
                    case string s when ex.Message.Contains("403 (Forbidden)"):
                        RC = 8403;
                        platformOutput.Message = ex.Message + " Possible cause: Insufficient permissions or missing authentication";
                        break;
                    default:
                        RC = HandleGeneralError(ex, ref platformOutput);
                        platformOutput.Message = ex.Message + ". General error";
                        break;
                }
                //RC = HandleGeneralError(ex, ref platformOutput);
            }
            finally
            {
                Logger.MethodEnd();
            }

            // Important:
            // 1.RC must be set to 0 in case of success, or 8000-9000 in case of an error.
            // 2.In case of an error, platformOutput.Message must be set with an informative error message, as it will be displayed to end user in PVWA.
            //   In case of success (RC = 0), platformOutput.Message can be left empty as it will be ignored.
            return RC;

        }
        private static async Task<string> GetAccessTokenAsync(string serviceAccountContent)
        {
            GoogleCredential credential;
            byte[] byteArray = Encoding.UTF8.GetBytes(serviceAccountContent);
            //using (var stream = new FileStream(serviceAccountFilePath, FileMode.Open, FileAccess.Read))
            using (var stream = new MemoryStream(byteArray))
            {
                credential = GoogleCredential.FromStream(stream)
                             .CreateScoped(new[] { "https://www.googleapis.com/auth/cloud-platform" });
            }
            var accessToken = await credential.UnderlyingCredential.GetAccessTokenForRequestAsync();
            return accessToken;
        }

    }
}
