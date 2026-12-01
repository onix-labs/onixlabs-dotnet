// Copyright 2020 ONIXLabs
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//    http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

// The Bouncy Castle oracle for the ECIES tests. It uses the Bouncy Castle Java provider's JCE ciphers, ECIESwithAES-CBC and
// ECIESwith<hash>andAES-CBC, as Java applications use them. See ../README.md.
//
//   java -cp bcprov.jar EciesOracle.java generate > generated.txt   Writes Bouncy Castle-made ciphertexts, one per line:
//                                                                   scheme curve recipient sharedInfo1 sharedInfo2 msg ct
//   java -cp bcprov.jar EciesOracle.java verify < candidates.txt    Decrypts the library's "bouncycastle" candidates, writing
//                                                                   "id plaintext" or "id FAIL".

import java.io.BufferedReader;
import java.io.InputStreamReader;
import java.math.BigInteger;
import java.security.KeyFactory;
import java.security.KeyPair;
import java.security.KeyPairGenerator;
import java.security.PrivateKey;
import java.security.SecureRandom;
import java.security.Security;
import java.security.spec.ECGenParameterSpec;
import java.util.HexFormat;
import javax.crypto.Cipher;
import org.bouncycastle.jce.ECNamedCurveTable;
import org.bouncycastle.jce.interfaces.ECPrivateKey;
import org.bouncycastle.jce.interfaces.ECPublicKey;
import org.bouncycastle.jce.provider.BouncyCastleProvider;
import org.bouncycastle.jce.spec.ECPrivateKeySpec;
import org.bouncycastle.jce.spec.IESParameterSpec;

public final class EciesOracle {
    private static final HexFormat HEX = HexFormat.of();
    private static final SecureRandom RANDOM = new SecureRandom();

    public static void main(String[] args) throws Exception {
        Security.addProvider(new BouncyCastleProvider());

        if (args.length == 1 && args[0].equals("generate")) generate();
        else if (args.length == 1 && args[0].equals("verify")) verify();
        else {
            System.err.println("usage: java -cp bcprov.jar EciesOracle.java generate | verify < candidates.txt");
            System.exit(2);
        }
    }

    private static void generate() throws Exception {
        String[][] configurations = {{"SHA1", "128", "128"}, {"SHA256", "128", "128"}, {"SHA256", "256", "256"}, {"SHA384", "128", "128"},
            {"SHA512", "256", "512"}};
        Object[][] cases = {{0, "", "", false}, {1, "", "", false}, {16, "", "", false}, {33, "", "", false}, {100, "0a0b", "", false},
            {100, "", "0c0d0e", false}, {100, "01", "0203", false}, {64, "", "", true}, {64, "0405", "06", true}};

        for (String curve : new String[] {"P-256", "P-384", "P-521", "secp256k1"})
        for (String[] configuration : configurations) {
            byte[] iv = new byte[16];
            RANDOM.nextBytes(iv);
            String scheme = "bouncycastle:" + configuration[0] + ":" + configuration[1] + ":" + configuration[2] + ":" + HEX.formatHex(iv);

            for (Object[] testCase : cases) {
                KeyPairGenerator generator = KeyPairGenerator.getInstance("EC", "BC");
                generator.initialize(new ECGenParameterSpec(curveName(curve)), RANDOM);
                KeyPair recipient = generator.generateKeyPair();
                byte[] message = new byte[(Integer) testCase[0]];
                RANDOM.nextBytes(message);

                Cipher cipher = Cipher.getInstance(cipherName(configuration[0]), "BC");
                cipher.init(Cipher.ENCRYPT_MODE, recipient.getPublic(), parameters(configuration, iv, (String) testCase[1],
                    (String) testCase[2], (Boolean) testCase[3]), RANDOM);
                byte[] ciphertext = cipher.doFinal(message);

                System.out.println(String.join(" ", scheme, curve, encode(recipient), dash((String) testCase[1]), dash((String) testCase[2]),
                    dash(HEX.formatHex(message)), HEX.formatHex(ciphertext)));
            }
        }
    }

    private static void verify() throws Exception {
        BufferedReader reader = new BufferedReader(new InputStreamReader(System.in));

        for (String line; (line = reader.readLine()) != null; ) {
            // id, scheme, curve, recipient, ephemeral, iv, sharedInfo1, sharedInfo2, msg, ct
            String[] fields = line.split(" ");
            if (fields.length != 10 || !fields[1].startsWith("bouncycastle:")) continue;

            String[] scheme = fields[1].split(":");
            int length = fields[2].equals("P-384") ? 48 : fields[2].equals("P-521") ? 66 : 32;
            byte[] recipient = HEX.parseHex(fields[3]);
            byte[] scalar = java.util.Arrays.copyOfRange(recipient, 1 + 2 * length, recipient.length);

            try {
                PrivateKey privateKey = KeyFactory.getInstance("EC", "BC").generatePrivate(
                    new ECPrivateKeySpec(new BigInteger(1, scalar), ECNamedCurveTable.getParameterSpec(curveName(fields[2]))));
                Cipher cipher = Cipher.getInstance(cipherName(scheme[1]), "BC");
                cipher.init(Cipher.DECRYPT_MODE, privateKey, parameters(new String[] {scheme[1], scheme[2], scheme[3]},
                    HEX.parseHex(scheme[4]), undash(fields[6]), undash(fields[7]), false));
                System.out.println(fields[0] + " " + HEX.formatHex(cipher.doFinal(HEX.parseHex(fields[9]))));
            } catch (Exception exception) {
                System.out.println(fields[0] + " FAIL " + exception);
            }
        }
    }

    private static IESParameterSpec parameters(String[] configuration, byte[] iv, String sharedInfo1, String sharedInfo2, boolean compress) {
        return new IESParameterSpec(sharedInfo1.isEmpty() ? null : HEX.parseHex(sharedInfo1),
            sharedInfo2.isEmpty() ? null : HEX.parseHex(sharedInfo2), Integer.parseInt(configuration[2]), Integer.parseInt(configuration[1]),
            iv, compress);
    }

    private static String cipherName(String hash) {
        return hash.equals("SHA1") ? "ECIESwithAES-CBC" : "ECIESwith" + hash + "andAES-CBC";
    }

    private static String curveName(String curve) {
        return switch (curve) {
            case "P-256" -> "secp256r1";
            case "P-384" -> "secp384r1";
            case "P-521" -> "secp521r1";
            default -> "secp256k1";
        };
    }

    private static String encode(KeyPair key) {
        ECPublicKey publicKey = (ECPublicKey) key.getPublic();
        ECPrivateKey privateKey = (ECPrivateKey) key.getPrivate();
        int length = (publicKey.getParameters().getCurve().getFieldSize() + 7) / 8;
        byte[] scalar = privateKey.getD().toByteArray();
        byte[] padded = new byte[length];
        int copy = Math.min(scalar.length, length);
        System.arraycopy(scalar, scalar.length - copy, padded, length - copy, copy);
        return HEX.formatHex(publicKey.getQ().getEncoded(false)) + HEX.formatHex(padded);
    }

    private static String dash(String value) {
        return value.isEmpty() ? "-" : value;
    }

    private static String undash(String value) {
        return value.equals("-") ? "" : value;
    }
}
