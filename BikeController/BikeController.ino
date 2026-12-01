// Steering sensors. The physical right sensor means the user is steering
// left, and the physical left sensor means the user is steering right.
const int steeringRightPin = A2;
const int steeringCenterPin = A0;
const int steeringLeftPin = A3;
const int hallPin = A1;

// Wheel circumference in meters
const float wheelCircumference = 2.1;

// Speed measurement
unsigned long lastPulseTime = 0;
unsigned long pulseInterval = 0;

float rpm = 0.0;
float speedMPH = 0.0;

// These Hall sensors are digital switches, like the speed Hall sensor.
// Most modules trigger LOW when the magnet is detected.
const int steeringTriggeredState = LOW;

// Button placeholder: 0 = not pressed
const int buttonPressed = 0;

void setup()
{
    Serial.begin(115200);

    pinMode(hallPin, INPUT_PULLUP);

    pinMode(steeringRightPin, INPUT_PULLUP);
    pinMode(steeringCenterPin, INPUT_PULLUP);
    pinMode(steeringLeftPin, INPUT_PULLUP);
}

void loop()
{
    bool rightTriggered =
        digitalRead(steeringRightPin) ==
        steeringTriggeredState;

    bool centerTriggered =
        digitalRead(steeringCenterPin) ==
        steeringTriggeredState;

    bool leftTriggered =
        digitalRead(steeringLeftPin) ==
        steeringTriggeredState;

    // Discrete steering value for serial monitoring.
    // Unity uses the three trigger states below to select
    // the actual steering angle.
    float steering = 0.0;

    if (rightTriggered &&
        centerTriggered &&
        !leftTriggered)
    {
        steering = -0.5;
    }
    else if (centerTriggered &&
             leftTriggered &&
             !rightTriggered)
    {
        steering = 0.5;
    }
    else if (rightTriggered &&
             !centerTriggered &&
             !leftTriggered)
    {
        steering = -1.0;
    }
    else if (leftTriggered &&
             !rightTriggered &&
             !centerTriggered)
    {
        steering = 1.0;
    }

    // Read wheel Hall sensor
    static int previousHallState = HIGH;
    int hallState = digitalRead(hallPin);

    // Detect HIGH-to-LOW transition
    if (previousHallState == HIGH &&
        hallState == LOW)
    {
        unsigned long currentTime = millis();

        // Debounce duplicate pulses
        if (lastPulseTime == 0 ||
            currentTime - lastPulseTime > 50)
        {
            if (lastPulseTime > 0)
            {
                pulseInterval =
                    currentTime - lastPulseTime;

                if (pulseInterval > 0)
                {
                    rpm =
                        60000.0 /
                        pulseInterval;

                    float speedMPS =
                        (rpm / 60.0) *
                        wheelCircumference;

                    speedMPH =
                        speedMPS *
                        2.23694;
                }
            }

            lastPulseTime = currentTime;
        }
    }

    previousHallState = hallState;

    // Stop reporting speed after one second without a pulse
    if (lastPulseTime > 0 &&
        millis() - lastPulseTime >= 1000)
    {
        rpm = 0.0;
        speedMPH = 0.0;
    }

    // Unity format:
    // steering,speed,button,
    // rightTriggered,centerTriggered,leftTriggered
    Serial.print(steering, 4);
    Serial.print(",");

    Serial.print(speedMPH, 2);
    Serial.print(",");

    Serial.print(buttonPressed);
    Serial.print(",");

    Serial.print(rightTriggered ? 1 : 0);
    Serial.print(",");

    Serial.print(centerTriggered ? 1 : 0);
    Serial.print(",");

    Serial.println(leftTriggered ? 1 : 0);

    delay(10);
}